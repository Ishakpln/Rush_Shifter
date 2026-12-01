using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>One captured picture splits, travels in rotating pieces and assembles as another.</summary>
public sealed class TearVehicleTransition : VehicleTransition
{
    [SerializeField, Range(8, 48)] private int pieceCount = 24;
    [Tooltip("0 makes tidy rectangular cuts; 1 uses fully randomized cut angles. Does not affect paths, rotation or timing.")]
    [SerializeField, Range(0f, 1f)] private float slicingIrregularity = 1f;
    [SerializeField, Min(0f)] private float assemblyGap = 0.5f;
    [Tooltip("1 gives evenly spaced departures. Higher values start sparsely and build to a faster migration rate.")]
    [SerializeField, Range(1f, 4f)] private float migrationAcceleration = 2f;
    [Tooltip("World units of forward assembly offset per unit of horizontal vehicle speed. Follows the direction of travel.")]
    [SerializeField, Min(0f)] private float forwardOffsetCoefficient = 0.3f;
    [SerializeField, Min(0f)] private float maxForwardOffset = 8f;
    [Tooltip("Extra space around the new vehicle when checking terrain and other solid obstacles.")]
    [SerializeField, Min(0f)] private float placementClearance = 0.1f;
    [Tooltip("How far to search near a blocked destination. Falls back to the current position if the incoming vehicle fits there.")]
    [SerializeField, Min(0f)] private float placementSearchDistance = 20f;
    [SerializeField, Min(0f)] private float pathSpread = 1.2f;
    [Tooltip("Maximum tilt in degrees while a piece travels. Lower values give gentler rotation; zero disables it.")]
    [SerializeField, Range(0f, 180f)] private float maxPieceRotation = 45f;
    [Tooltip("Use new cuts, paths and departure order for each transformation.")]
    [SerializeField] private bool randomizeEachTime = true;
    [SerializeField] private int seed = 1741;
    [Tooltip("Optional lightning tether from each piece's final assembly position to its moving center.")]
    [SerializeField] private ShiftAnimLightning lightningPrefab;
    [Tooltip("One-shot sparks at each piece's departure and arrival. Sparks do not delay the vehicle handoff.")]
    [SerializeField] private ShiftAnimSpark sparkPrefab;
    [SerializeField] private AudioClip pieceDepartureSound;
    [SerializeField] private AudioClip pieceArrivalSound;
    [SerializeField, Range(0f, 1f)] private float pieceDepartureVolume = 0.22f;
    [SerializeField, Range(0f, 1f)] private float pieceArrivalVolume = 0.28f;
    [Header("After Transformation Sound")]
    [Tooltip("Plays once after a successful Tear transformation, at its original pitch.")]
    [SerializeField] private AudioClip afterTransformingSound;
    [SerializeField, Range(0f, 1f)] private float afterTransformingVolume = 1f;

    [Header("After Transformation Lightning")]
    [Tooltip("Real-time seconds for the lightning burst to fade away. Zero disables it.")]
    [SerializeField, Min(0f)] private float afterLightningDuration = 0.65f;
    [SerializeField, Range(0, 32)] private int afterLightningBolts = 14;
    [Tooltip("Initial brightness multiplier, fading quickly along with the number of active bolts.")]
    [SerializeField, Min(0f)] private float afterLightningIntensity = 2.5f;
    [SerializeField, Min(0.01f)] private float afterLightningPeriod = 0.04f;
    [SerializeField, Min(0.001f)] private float afterLightningWidth = 0.18f;

    private sealed class Piece
    {
        public Vector2[] polygon;
        public Vector2 center, scatter;
        public Vector3 start, end, controlA, controlB;
        public float spin, delay, travelDuration, tearDuration;
        public int firstVertex, vertexCount;
        public ShiftAnimLightning lightning;
        public bool departureSparkPlayed, arrivalSparkPlayed;
    }

    private VehicleSnapshot before, after;
    private readonly List<Piece> pieces = new List<Piece>();
    private Mesh mesh;
    private Material material;
    private Vector3[] vertices;
    private Color[] colors;
    private Vector2[] coordinates;
    private Vector3 destinationCenter, preferredDestinationCenter;
    private VehicleTransitionPlacement placement;
    private bool hasDestination;
    private Vector3 startingBodyPosition;
    private Vector3 previousSourcePosition;
    private Quaternion bodyRotation;
    private Vector2 sizeRatio;
    private float completionProgress;
    private LightningGlowScope glow;
    private readonly List<ShiftAnimSpark> sparks = new List<ShiftAnimSpark>();
    private int effectsSortingLayerID, effectsSortingOrder;

    protected override void OnBegin()
    {
        Context.KeepSourcePhysics = true;
        Shader shader = ProjectAssets.Current.VehicleFragments;
        if (shader == null) throw new InvalidOperationException("VehicleFragments shader is missing.");
        before = VehicleSnapshot.Capture(Context.Source);
        after = VehicleSnapshot.Capture(Context.Target);
        bodyRotation = Context.Source.Body.transform.rotation;
        startingBodyPosition = Context.Target.Body.transform.position;
        previousSourcePosition = Context.Source.Body.transform.position;
        Vector3 sourceCenter = Context.Source.Body.transform.position + bodyRotation * before.bounds.center;
        transform.SetPositionAndRotation(sourceCenter, bodyRotation);

        // Stationary cars assemble above. Speed moves the destination ahead, with a capped offset.
        Vector3 up = Quaternion.Inverse(bodyRotation) * Vector3.up;
        Vector3 right = Quaternion.Inverse(bodyRotation) * Vector3.right;
        float sourceHeight = Mathf.Abs(up.x) * before.bounds.size.x + Mathf.Abs(up.y) * before.bounds.size.y;
        float targetHeight = Mathf.Abs(up.x) * after.bounds.size.x + Mathf.Abs(up.y) * after.bounds.size.y;
        float sourceWidth = Mathf.Abs(right.x) * before.bounds.size.x + Mathf.Abs(right.y) * before.bounds.size.y;
        float targetWidth = Mathf.Abs(right.x) * after.bounds.size.x + Mathf.Abs(right.y) * after.bounds.size.y;
        float forward = Mathf.Clamp(Context.Source.Body.linearVelocity.x * Mathf.Max(0f, forwardOffsetCoefficient),
            -Mathf.Max(0f, maxForwardOffset), Mathf.Max(0f, maxForwardOffset));
        float moving = Mathf.SmoothStep(0f, 1f, Mathf.Abs(forward) / Mathf.Max(0.01f, (sourceWidth + targetWidth) * 0.5f + assemblyGap));
        preferredDestinationCenter = right * forward + up * (((sourceHeight + targetHeight) * 0.5f + assemblyGap) * (1f - moving));
        if (!IsPreview) placement = new VehicleTransitionPlacement(Context.Source, Context.Target, after.bounds);
        if (!UpdateDestination()) throw new InvalidOperationException("No clear space for the selected vehicle near the transformation.");
        sizeRatio = new Vector2(after.bounds.size.x / before.bounds.size.x, after.bounds.size.y / before.bounds.size.y);

        material = new Material(shader) { name = "Vehicle fragments (runtime)" };
        material.mainTexture = before.texture;
        material.SetTexture("_TargetTex", after.texture);
        mesh = new Mesh { name = "Irregular vehicle pieces" };
        mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = gameObject.AddComponent<MeshRenderer>();
        var top = Context.Source.GetComponentsInChildren<SpriteRenderer>()
            .OrderBy(s => SortingLayer.GetLayerValueFromID(s.sortingLayerID)).ThenBy(s => s.sortingOrder).Last();
        renderer.sortingLayerID = top.sortingLayerID;
        renderer.sortingOrder = top.sortingOrder + 1;
        renderer.sharedMaterial = material;
        effectsSortingLayerID = renderer.sortingLayerID;
        effectsSortingOrder = renderer.sortingOrder + 1;
        BuildPieces(up);
        completionProgress = pieces.Max(piece => piece.delay + piece.tearDuration + piece.travelDuration);
        if (lightningPrefab != null || sparkPrefab != null)
        {
            // Bloom needs an HDR camera and post-processing, only while this effect is active.
            glow = LightningGlowScope.Acquire(EffectCamera);
        }
        if (lightningPrefab != null)
        {
            foreach (Piece piece in pieces)
            {
                piece.lightning = Instantiate(lightningPrefab, transform);
                PrepareVisual(piece.lightning.gameObject);
                piece.lightning.SetSorting(renderer.sortingLayerID, renderer.sortingOrder - 1);
            }
        }
        Draw(0f);
    }

    private void BuildPieces(Vector3 up)
    {
        var random = randomizeEachTime ? new System.Random(Guid.NewGuid().GetHashCode()) : new System.Random(seed);
        var polygons = new List<List<Vector2>> { new List<Vector2> { Vector2.zero, Vector2.right, Vector2.one, Vector2.up } };
        // Slice convex polygons with irregular lines. The resulting pieces exactly tile both pictures.
        for (int split = 1; split < Mathf.Clamp(pieceCount, 8, 48); split++)
        {
            int largest = 0;
            for (int i = 1; i < polygons.Count; i++)
                if (Area(polygons[i]) > Area(polygons[largest])) largest = i;
            List<Vector2> polygon = polygons[largest];
            Vector2 center = Centroid(polygon);
            Vector2 min = polygon[0], max = polygon[0];
            foreach (Vector2 vertex in polygon)
            {
                min = Vector2.Min(min, vertex);
                max = Vector2.Max(max, vertex);
            }
            Vector2 size = Vector2.Scale(max - min, before.bounds.size);
            float tidyAngle = size.x >= size.y ? 0f : Mathf.PI * 0.5f;
            float randomAngle = (float)random.NextDouble() * Mathf.PI;
            // Line directions repeat every 180 degrees. Blend along the shortest turn from a tidy cut.
            float deviation = Mathf.Repeat(randomAngle - tidyAngle + Mathf.PI * 0.5f, Mathf.PI) - Mathf.PI * 0.5f;
            float angle = tidyAngle + deviation * Mathf.Clamp01(slicingIrregularity);
            Vector2 normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float distance = Vector2.Dot(center, normal);
            var left = Clip(polygon, normal, distance);
            var right = Clip(polygon, -normal, -distance);
            polygons[largest] = left;
            polygons.Add(right);
        }

        int count = 0;
        Vector3 side = Vector3.Cross(up, Vector3.forward);
        // Peel from the picture's perimeter inward. Randomize ties without allowing
        // an interior piece to leave ahead of a piece touching the outside edge.
        var departureOrder = polygons.Select((polygon, index) => new
        {
            index,
            edgeDistance = polygon.Min(vertex => DistanceFromEdge(vertex)),
            centerDistance = DistanceFromEdge(Centroid(polygon)),
            tie = random.NextDouble()
        }).OrderBy(piece => piece.edgeDistance).ThenBy(piece => piece.centerDistance).ThenBy(piece => piece.tie).ToArray();
        int[] departureRanks = new int[polygons.Count];
        for (int rank = 0; rank < departureOrder.Length; rank++) departureRanks[departureOrder[rank].index] = rank;
        foreach (List<Vector2> polygon in polygons)
        {
            Vector2 center = Centroid(polygon);
            float direction = center.x < 0.5f ? -1f : 1f;
            Vector3 start = Vector2.Scale(center - Vector2.one * 0.5f, before.bounds.size);
            Vector3 end = destinationCenter + (Vector3)Vector2.Scale(center - Vector2.one * 0.5f, after.bounds.size);
            Vector3 scatter = side * (direction * (0.15f + (float)random.NextDouble() * 0.22f))
                + up * (((float)random.NextDouble() - 0.5f) * 0.4f);
            float bend = pathSpread * (0.45f + (float)random.NextDouble() * 1.2f);
            var piece = new Piece
            {
                polygon = polygon.ToArray(), center = center, start = start, end = end, scatter = scatter,
                controlA = start + scatter + side * direction * bend + up * (destinationCenter.magnitude * (0.05f + (float)random.NextDouble() * 0.3f)),
                controlB = end + side * direction * bend * (0.4f + (float)random.NextDouble()) + up * (destinationCenter.magnitude * ((float)random.NextDouble() * 0.3f - 0.08f)),
                spin = direction * Mathf.Max(0f, maxPieceRotation) * (0.25f + (float)random.NextDouble() * 0.75f),
                delay = Mathf.Pow(departureRanks[pieces.Count] / (float)(polygons.Count - 1), 1f / Mathf.Max(1f, migrationAcceleration)) * 0.55f,
                travelDuration = 0.22f + (float)random.NextDouble() * 0.1f,
                tearDuration = 0.04f + (float)random.NextDouble() * 0.03f,
                firstVertex = count, vertexCount = (polygon.Count - 2) * 3
            };
            pieces.Add(piece);
            count += piece.vertexCount;
        }
        vertices = new Vector3[count];
        coordinates = new Vector2[count];
        colors = new Color[count];
        foreach (Piece piece in pieces)
        {
            int index = piece.firstVertex;
            for (int i = 1; i < piece.polygon.Length - 1; i++)
            {
                coordinates[index++] = piece.polygon[0];
                coordinates[index++] = piece.polygon[i];
                coordinates[index++] = piece.polygon[i + 1];
            }
        }
        mesh.vertices = vertices;
        mesh.uv = coordinates;
        mesh.triangles = Enumerable.Range(0, count).ToArray();
    }

    protected override IEnumerator Animate(float duration)
    {
        float arrivalTime = duration;
        for (float elapsed = 0f; elapsed < arrivalTime; elapsed += AnimationDeltaTime)
        {
            FollowSourceMotion();
            if (!UpdateDestination()) { RejectTarget(); yield break; }
            float progress = elapsed / arrivalTime * completionProgress;
            Draw(progress);
            PositionTarget(elapsed / arrivalTime);
            yield return null;
        }
        FollowSourceMotion();
        if (!UpdateDestination()) { RejectTarget(); yield break; }
        Draw(completionProgress);
        PositionTarget(1f);
    }

    private void Draw(float progress)
    {
        foreach (Piece piece in pieces)
        {
            // Waiting pieces remain exactly in place until their individual tear/departure time.
            float localTime = progress - piece.delay;
            float tear = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / piece.tearDuration));
            float travel = Mathf.Clamp01((localTime - piece.tearDuration) / piece.travelDuration);
            // Ease in only: start gently, keep moving into the destination, then stop immediately.
            float t = travel * travel;
            Vector3 start = piece.start + (Vector3)piece.scatter;
            Vector3 center = localTime < piece.tearDuration ? piece.start + (Vector3)piece.scatter * tear
                : Bezier(start, piece.controlA, piece.controlB, piece.end, t);
            Vector3 worldCenter = transform.TransformPoint(center);
            if (piece.lightning != null)
                piece.lightning.SetEndpoints(transform.TransformPoint(piece.end), worldCenter,
                    localTime > 0f);
            if (localTime > 0f && !piece.departureSparkPlayed)
            {
                piece.departureSparkPlayed = true;
                SpawnSpark(piece.start);
                if (!IsPreview) VehicleTransitionSound.Play(pieceDepartureSound, pieceDepartureVolume, UnityEngine.Random.Range(0.92f, 1.08f));
            }
            if (travel >= 1f && !piece.arrivalSparkPlayed)
            {
                piece.arrivalSparkPlayed = true;
                SpawnSpark(piece.end);
                if (!IsPreview) VehicleTransitionSound.Play(pieceArrivalSound, pieceArrivalVolume, UnityEngine.Random.Range(0.94f, 1.06f));
            }
            float rotation = piece.spin * Mathf.Sin(t * Mathf.PI);
            Quaternion turn = Quaternion.Euler(0f, 0f, rotation);
            Vector2 scale = Vector2.Lerp(Vector2.one, sizeRatio, t);
            // Small gaps reveal the cuts; they disappear completely when reassembled.
            float shrink = 1f - 0.035f * tear * (1f - t);
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, t));
            for (int i = piece.firstVertex; i < piece.firstVertex + piece.vertexCount; i++)
            {
                Vector2 offset = Vector2.Scale(coordinates[i] - piece.center, before.bounds.size);
                offset = Vector2.Scale(offset, scale) * shrink;
                vertices[i] = center + turn * (Vector3)offset;
                colors[i] = new Color(1f, 1f, 1f, blend);
            }
        }
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.RecalculateBounds();
    }

    private void PositionTarget(float progress)
    {
        if (Context.Target == null) return;
        Transform root = Context.Target.transform;
        root.rotation = bodyRotation * Quaternion.Inverse(Context.Target.Body.transform.rotation) * root.rotation;
        Vector3 finalBodyPosition = transform.TransformPoint(destinationCenter) - bodyRotation * after.bounds.center;
        // Let the camera follow the hidden vehicle gradually instead of teleporting
        // its target when the finished picture is replaced by the real vehicle.
        Vector3 desiredBodyPosition = Vector3.Lerp(startingBodyPosition, finalBodyPosition, Mathf.SmoothStep(0f, 1f, progress));
        root.position += desiredBodyPosition - Context.Target.Body.transform.position;
        Physics2D.SyncTransforms();
        Context.CopySourceMotionToTarget();
    }

    private void FollowSourceMotion()
    {
        if (Context.Source == null) return;
        Vector3 position = Context.Source.Body.transform.position;
        Vector3 delta = position - previousSourcePosition;
        transform.position += delta;
        startingBodyPosition += delta;
        previousSourcePosition = position;
    }

    private bool UpdateDestination()
    {
        if (IsPreview) { destinationCenter = preferredDestinationCenter; return true; }
        // Keep a clear choice stable instead of jumping back after an obstacle moves away.
        if (hasDestination && placement.Find(transform.TransformPoint(destinationCenter), bodyRotation, after.bounds.center,
            placementClearance, 0f, Mathf.Max(0f, maxForwardOffset), transform.position.x, out _)) return true;
        Vector3 preferred = transform.TransformPoint(preferredDestinationCenter);
        if (!placement.Find(preferred, bodyRotation, after.bounds.center, placementClearance, placementSearchDistance,
            Mathf.Max(0f, maxForwardOffset), transform.position.x, out Vector3 clear)) return false;
        Vector3 destination = transform.InverseTransformPoint(clear);
        Vector3 change = destination - destinationCenter;
        destinationCenter = destination;
        hasDestination = true;
        // Keep every shard's curved path attached if terrain or a moving obstacle changes the available space.
        foreach (Piece piece in pieces) { piece.end += change; piece.controlB += change; }
        return true;
    }

    private void SpawnSpark(Vector3 localPosition)
    {
        if (sparkPrefab == null) return;
        var spark = Instantiate(sparkPrefab, transform.TransformPoint(localPosition), Quaternion.identity, transform);
        PrepareVisual(spark.gameObject);
        spark.SetSorting(effectsSortingLayerID, effectsSortingOrder);
        sparks.Add(spark);
    }

    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
    }

    private static List<Vector2> Clip(List<Vector2> polygon, Vector2 normal, float distance)
    {
        var result = new List<Vector2>();
        Vector2 previous = polygon[polygon.Count - 1];
        float previousSide = Vector2.Dot(previous, normal) - distance;
        foreach (Vector2 current in polygon)
        {
            float side = Vector2.Dot(current, normal) - distance;
            if ((side >= 0f) != (previousSide >= 0f))
                result.Add(Vector2.Lerp(previous, current, previousSide / (previousSide - side)));
            if (side >= 0f) result.Add(current);
            previous = current;
            previousSide = side;
        }
        return result;
    }

    private static float Area(List<Vector2> polygon)
    {
        float area = 0f;
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
            area += a.x * b.y - a.y * b.x;
        }
        return Mathf.Abs(area) * 0.5f;
    }

    private static float DistanceFromEdge(Vector2 point) => Mathf.Min(Mathf.Min(point.x, 1f - point.x), Mathf.Min(point.y, 1f - point.y));

    private static Vector2 Centroid(List<Vector2> polygon)
    {
        Vector2 sum = Vector2.zero;
        foreach (Vector2 point in polygon) sum += point;
        return sum / polygon.Count;
    }

    protected override void OnCleanup()
    {
        if (placement != null && Context.Target != null && !Context.TargetRejected)
        {
            if (UpdateDestination()) PositionTarget(1f);
            else RejectTarget();
        }
        glow?.Dispose();
        before?.Dispose();
        after?.Dispose();
        if (mesh != null) Destroy(mesh);
        if (material != null) Destroy(material);
    }

    protected override void OnCompleted()
    {
        VehicleTransitionSound.Play(afterTransformingSound, afterTransformingVolume);
        Volume volume = GetComponent<Volume>();
        VehicleLightningBurst.Play(Context.Target, after.bounds, lightningPrefab, volume != null ? volume.sharedProfile : null,
            afterLightningDuration, afterLightningBolts, afterLightningIntensity, afterLightningPeriod, afterLightningWidth);
    }
}

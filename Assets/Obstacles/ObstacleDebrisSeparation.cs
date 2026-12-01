using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

// Only used when whole, overlapping boards detach. Cut rock/log cells already
// tile their source silhouette and keep their original spawn positions.
internal static class ObstacleDebrisSeparation
{
    private const int Iterations = 48;
    private static readonly ProfilerMarker separationMarker = new ProfilerMarker("Obstacles.Separate detached planks");

    private sealed class Board
    {
        public readonly PolygonCollider2D collider;
        public readonly Rigidbody2D body;
        public readonly List<Vector2> hull;
        public readonly Vector2 min, max;
        public Vector2 position;
        public bool worldClear;
        public Board(PolygonCollider2D collider)
        {
            this.collider = collider; body = collider.attachedRigidbody;
            position = body.position;
            var points = new List<Vector2>();
            for (int i = 0; i < collider.pathCount; i++) points.AddRange(collider.GetPath(i));
            hull = ObstacleFractureGeometry.ConvexHull(points);
            min = max = hull[0];
            foreach (Vector2 point in hull) { min = Vector2.Min(min, point); max = Vector2.Max(max, point); }
        }
    }

    private readonly struct Axis
    {
        public readonly Vector2 direction;
        public readonly float minA, maxA, minB, maxB;
        public Axis(Vector2 direction, Board a, Board b)
        {
            this.direction = direction;
            Project(a.hull, direction, out minA, out maxA);
            Project(b.hull, direction, out minB, out maxB);
        }
    }

    private sealed class Pair
    {
        public readonly Board a, b;
        public readonly List<Axis> axes;
        public Pair(Board a, Board b)
        {
            this.a = a; this.b = b;
            axes = new List<Axis>(a.hull.Count + b.hull.Count);
            // The release solver translates bodies without rotating them.
            // Project each fixed hull once instead of for every solver pass.
            for (int shape = 0; shape < 2; shape++)
            {
                var edges = shape == 0 ? a.hull : b.hull;
                for (int i = 0; i < edges.Count; i++)
                {
                    Vector2 edge = edges[(i + 1) % edges.Count] - edges[i];
                    if (edge.sqrMagnitude > .00000001f)
                        axes.Add(new Axis(Vector2.Perpendicular(edge).normalized, a, b));
                }
            }
        }
    }

    private sealed class WorldQuery
    {
        private readonly struct Solid
        {
            public readonly Vector2 min, max;
            public Solid(Bounds bounds) { min = bounds.min; max = bounds.max; }
        }
        private readonly PhysicsScene2D scene;
        private readonly ContactFilter2D filter;
        private readonly Transform group, assembly;
        private readonly List<Solid> solids = new List<Solid>();
        private Collider2D[] results = new Collider2D[32];
        private Vector2 min, max;

        public WorldQuery(List<Board> boards, ContactFilter2D filter, Transform group, Transform assembly)
        {
            scene = group.gameObject.scene.GetPhysicsScene2D(); this.filter = filter;
            this.group = group; this.assembly = assembly;
            min = boards[0].position + boards[0].min; max = boards[0].position + boards[0].max;
            foreach (Board board in boards)
            { min = Vector2.Min(min, board.position + board.min); max = Vector2.Max(max, board.position + board.max); }
            Refresh();
        }

        private void Refresh()
        {
            min -= Vector2.one; max += Vector2.one;
            int count;
            // Grow rather than dropping nearby solids in a densely populated area.
            while ((count = scene.OverlapBox((min + max) * .5f, max - min, 0f, filter, results)) == results.Length)
                System.Array.Resize(ref results, results.Length * 2);
            solids.Clear();
            for (int i = 0; i < count; i++)
            {
                var collider = results[i];
                if (collider == null || collider.isTrigger || collider.transform.IsChildOf(group) || collider.transform.IsChildOf(assembly)) continue;
                solids.Add(new Solid(collider.bounds));
            }
        }

        public bool MayTouch(Board board, Vector2 displacement, float gap)
        {
            Vector2 low = board.position + board.min + Vector2.Min(displacement, Vector2.zero) - Vector2.one * gap;
            Vector2 high = board.position + board.max + Vector2.Max(displacement, Vector2.zero) + Vector2.one * gap;
            if (low.x < min.x || low.y < min.y || high.x > max.x || high.y > max.y)
            { min = Vector2.Min(min, low); max = Vector2.Max(max, high); Refresh(); }
            foreach (Solid solid in solids)
            {
                // A board already above/beside a solid cannot reach it while
                // moving parallel to or farther away from that separating axis.
                Vector2 startMin = board.position + board.min, startMax = board.position + board.max;
                if ((startMin.x > solid.max.x + .0001f && displacement.x >= 0f)
                    || (startMax.x < solid.min.x - .0001f && displacement.x <= 0f)
                    || (startMin.y > solid.max.y + .0001f && displacement.y >= 0f)
                    || (startMax.y < solid.min.y - .0001f && displacement.y <= 0f)) continue;
                if (high.x >= solid.min.x && low.x <= solid.max.x && high.y >= solid.min.y && low.y <= solid.max.y) return true;
            }
            return false;
        }
    }

    public static void Separate(List<PolygonCollider2D> colliders, Transform group, Transform assembly)
    {
        if (colliders.Count == 0) return;
        using var sample = separationMarker.Auto();
        // Leave room for the physics engine's contact skin outside the paths.
        float gap = Mathf.Max(.03f, Physics2D.defaultContactOffset * 2f + .01f);
        var boards = new List<Board>(colliders.Count);
        foreach (var collider in colliders) boards.Add(new Board(collider));
        var pairs = new List<Pair>(boards.Count * (boards.Count - 1) / 2);
        for (int i = 0; i < boards.Count; i++) for (int j = i + 1; j < boards.Count; j++)
            pairs.Add(new Pair(boards[i], boards[j]));
        var contacts = new List<Collider2D>(16);
        var hits = new List<RaycastHit2D>(16);
        var filter = new ContactFilter2D(); filter.SetLayerMask(Physics2D.GetLayerCollisionMask(colliders[0].gameObject.layer));
        filter.useTriggers = false;
        Physics2D.SyncTransforms();
        var world = new WorldQuery(boards, filter, group, assembly);
        for (int iteration = 0; iteration < Iterations; iteration++)
        {
            bool moved = false;
            foreach (Pair pair in pairs)
            {
                Board a = pair.a, b = pair.b;
                if (!Separation(pair, gap, out Vector2 correction)) continue;
                // Move lighter boards farther while preserving the group's
                // center of mass for board-to-board separation.
                float share = b.body.mass / (a.body.mass + b.body.mass);
                moved |= MoveSafely(a, correction * share, filter, hits, group, assembly, gap, world);
                moved |= MoveSafely(b, -correction * (1f - share), filter, hits, group, assembly, gap, world);
            }
            // Ground and the ramming vehicle are solid too. Do not resolve
            // crossed boards by pushing one into the road or the player.
            foreach (Board board in boards)
            {
                // Once clear, the swept moves above keep the board clear. Only
                // boards still being freed from an initial overlap need a query.
                if (board.worldClear) continue;
                if (!world.MayTouch(board, Vector2.zero, gap)) { board.worldClear = true; continue; }
                bool depenetrated = false;
                board.collider.Overlap(filter, contacts);
                foreach (Collider2D other in contacts)
                {
                    if (other == null || other.isTrigger || other.transform.IsChildOf(group) || other.transform.IsChildOf(assembly)) continue;
                    ColliderDistance2D distance = board.collider.Distance(other);
                    if (!distance.isValid || !distance.isOverlapped || distance.distance >= -.001f) continue;
                    Move(board, distance.normal * (distance.distance - gap));
                    moved = depenetrated = true;
                }
                board.worldClear = !depenetrated;
            }
            if (!moved) break;
        }
        // Rigidbody2D.position updates native query shapes immediately. Publish
        // the final visual poses together, then sync the scene once, rather than
        // synchronizing every terrain/vehicle transform after each board move.
        foreach (Board board in boards)
        {
            Vector3 visual = board.collider.transform.position;
            visual.x = board.position.x; visual.y = board.position.y;
            board.collider.transform.position = visual;
        }
        Physics2D.SyncTransforms();
    }

    private static bool MoveSafely(Board board, Vector2 displacement, ContactFilter2D filter,
        List<RaycastHit2D> hits, Transform group, Transform assembly, float gap, WorldQuery world)
    {
        float length = displacement.magnitude;
        if (length < .00001f) return false;
        // Board-to-board separation is already handled by SAT. Only pay for
        // an exact native shape cast if the swept bounds can reach a world solid.
        if (!world.MayTouch(board, displacement, gap)) { Move(board, displacement); return true; }
        Vector2 direction = displacement / length;
        // Depenetration alone cannot tell which side of a thin road a board
        // started on. Sweep each move so it never crosses that road first.
        board.collider.Cast(direction, filter, hits, length + gap);
        float allowed = length;
        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null || hit.transform.IsChildOf(group) || hit.transform.IsChildOf(assembly)) continue;
            if (Vector2.Dot(direction, hit.normal) >= 0f) continue;
            allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - gap));
        }
        if (allowed < .00001f) return false;
        Move(board, direction * allowed);
        return true;
    }

    private static void Move(Board board, Vector2 displacement)
    {
        board.position += displacement;
        board.body.position = board.position;
    }

    private static bool Separation(Pair pair, float gap, out Vector2 correction)
    {
        correction = Vector2.zero; float least = float.PositiveInfinity;
        // Project relative positions to retain accuracy kilometres along a level.
        Board a = pair.a, b = pair.b;
        Vector2 offset = a.position - b.position;
        if (a.max.x + offset.x + gap <= b.min.x || b.max.x + gap <= a.min.x + offset.x
            || a.max.y + offset.y + gap <= b.min.y || b.max.y + gap <= a.min.y + offset.y) return false;
        foreach (Axis axis in pair.axes)
        {
            float shift = Vector2.Dot(offset, axis.direction);
            float minA = axis.minA + shift, maxA = axis.maxA + shift;
            if (maxA + gap <= axis.minB || axis.maxB + gap <= minA) return false;
            float positive = axis.maxB - minA + gap, negative = maxA - axis.minB + gap;
            float push = positive < negative ? positive : -negative;
            if (Mathf.Abs(push) < least) { least = Mathf.Abs(push); correction = axis.direction * push; }
        }
        return correction.sqrMagnitude > .00000001f;
    }

    private static void Project(List<Vector2> polygon, Vector2 axis, out float min, out float max)
    {
        min = max = Vector2.Dot(polygon[0], axis);
        for (int i = 1; i < polygon.Count; i++)
        {
            float value = Vector2.Dot(polygon[i], axis); min = Mathf.Min(min, value); max = Mathf.Max(max, value);
        }
    }
}

using UnityEngine;
using System;
using System.Collections.Generic;

[ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(-200)]
[RequireComponent(typeof(TerrainData))]
public sealed class TerrainStreaming : MonoBehaviour
{
    [SerializeField, Min(10f)] private float buffer = 100f;
    [SerializeField, Min(0f)] private float speedLookAhead = 2f;
    [Tooltip("Chunks stay inactive outside Play mode. Terrain data and markers remain available.")]
    [SerializeField] private bool hideChunksInEditor = true;
    private TerrainData terrain;
    private Camera view;
    private Transform player;
    private Rigidbody2D playerBody;
    private TerrainChunk preview;
    private struct Entry { public TerrainChunk chunk; public float left, right; }
    private Entry[] entries = Array.Empty<Entry>();
    private int revision = -1;
    private Matrix4x4 matrix;
    private HashSet<TerrainChunk> active = new HashSet<TerrainChunk>();
    private HashSet<TerrainChunk> wanted = new HashSet<TerrainChunk>();
    private Rigidbody2D[] levelBodies = Array.Empty<Rigidbody2D>();
    private readonly Dictionary<GameObject, Rigidbody2D[]> actors = new Dictionary<GameObject, Rigidbody2D[]>();
    public Transform Player => player;

    public void RegisterActor(GameObject actor)
    {
        if (actor == null) return;
        actors[actor] = actor.GetComponentsInChildren<Rigidbody2D>(true);
        Refresh();
    }

    public void UnregisterActor(GameObject actor) { if (actor != null) actors.Remove(actor); }

    public void EnsureGroundAt(float worldX)
    {
        Refresh();
        wanted.Clear();
        AddRange(worldX - 10f, worldX + 10f);
        foreach (var chunk in wanted) { chunk.gameObject.SetActive(true); active.Add(chunk); }
        wanted.Clear();
    }

    public void SetTargets(Camera camera, Transform target)
    {
        view = camera; player = target;
        playerBody = target != null ? target.GetComponent<Rigidbody2D>() : null;
        CacheLevelBodies();
        // Prefab editing may leave this component disabled. Assigning gameplay
        // targets must resume its frame updates, not just refresh the spawn once.
        if (Application.IsPlaying(gameObject) && !enabled) enabled = true;
        Refresh();
    }

    public void Preview(TerrainChunk chunk) { preview = chunk; Refresh(); }
    private void OnEnable() { terrain = GetComponent<TerrainData>(); CacheLevelBodies(); Refresh(); }
    private void Update() { Refresh(); }
    private void FixedUpdate() { if (Application.IsPlaying(gameObject)) Refresh(); }

    private void CacheLevelBodies()
    {
        Level level = GetComponentInParent<Level>();
        levelBodies = level != null ? level.GetComponentsInChildren<Rigidbody2D>(true) : Array.Empty<Rigidbody2D>();
    }

    public void Refresh()
    {
        if (terrain == null) terrain = GetComponent<TerrainData>();
        if (terrain == null) return;
        if (revision != terrain.ChunkRevision || entries.Length != terrain.Chunks.Count || matrix != transform.localToWorldMatrix)
        {
            entries = new Entry[terrain.Chunks.Count];
            for (int i = 0; i < entries.Length; i++)
            {
                var chunk = terrain.Chunks[i];
                entries[i] = new Entry { chunk = chunk, left = chunk != null ? chunk.MinX : float.PositiveInfinity, right = chunk != null ? chunk.MaxX : float.PositiveInfinity };
                if (chunk != null && chunk.gameObject.activeSelf) active.Add(chunk);
            }
            Array.Sort(entries, (a, b) => a.left.CompareTo(b.left));
            revision = terrain.ChunkRevision; matrix = transform.localToWorldMatrix;
        }
        bool playing = Application.IsPlaying(gameObject);
        if (!playing)
        {
            foreach (var entry in entries)
                if (entry.chunk != null && entry.chunk.gameObject.activeSelf == hideChunksInEditor) entry.chunk.gameObject.SetActive(!hideChunksInEditor);
            active.Clear(); return;
        }
        if (playing && view == null) view = Camera.main;
        // Camera motion can lead or lag the chassis. Keep both ranges, including the
        // ground below a flying vehicle; vertical screen visibility is not a cutoff.
        float center = view != null ? view.transform.position.x : player != null ? player.position.x : transform.position.x;
        float half = view != null && view.orthographic ? view.orthographicSize * view.aspect : 30f;
        float margin = Mathf.Max(10f, buffer);
        float left = center - half - margin, right = center + half + margin;
        if (player != null)
        {
            float travel = playerBody != null ? playerBody.linearVelocity.x * Mathf.Max(0f, speedLookAhead) : 0f;
            // Rigidbody position is the physics position; its rendered Transform
            // can lag behind when interpolation is enabled or after teleporting.
            float playerX = playerBody != null ? playerBody.position.x : player.position.x;
            left = Mathf.Min(left, playerX - margin, playerX + travel - margin);
            right = Mathf.Max(right, playerX + margin, playerX + travel + margin);
        }
        wanted.Clear();
        AddRange(left, right);
        // Existing enemies/physics props belong to Level rather than to the test
        // car. Keep support under them so streaming cannot make them fall away.
        foreach (var body in levelBodies)
        {
            AddBodyRange(body);
        }
        foreach (var actor in actors)
            if (actor.Key != null) foreach (var body in actor.Value) AddBodyRange(body);
        if (preview != null) wanted.Add(preview);
        foreach (var chunk in active) if (chunk != null && !wanted.Contains(chunk)) chunk.gameObject.SetActive(false);
        foreach (var chunk in wanted) if (!chunk.gameObject.activeSelf) chunk.gameObject.SetActive(true);
        var swap = active; active = wanted; wanted = swap;
    }

    private void AddBodyRange(Rigidbody2D body)
    {
        if (body == null || !body.gameObject.activeInHierarchy || !body.simulated || body.bodyType == RigidbodyType2D.Static) return;
        float x = body.position.x, future = x + body.linearVelocity.x * Mathf.Max(0f, speedLookAhead);
        AddRange(Mathf.Min(x, future) - 10f, Mathf.Max(x, future) + 10f);
    }

    private void AddRange(float left, float right)
    {
        // Chunk spans are ordered and non-overlapping. Find the first relevant
        // span without traversing every chunk of a long level each frame.
        int low = 0, high = entries.Length;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (entries[middle].right < left) low = middle + 1; else high = middle;
        }
        for (int i = low; i < entries.Length && entries[i].left <= right; i++)
            if (entries[i].chunk != null) wanted.Add(entries[i].chunk);
    }
}

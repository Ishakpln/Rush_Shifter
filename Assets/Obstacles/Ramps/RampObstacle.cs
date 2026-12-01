using System.Collections.Generic;
using UnityEngine;

// Passive, solid road furniture. Existing obstacle weapons can destroy it;
// driving over the deck does not damage or displace the ramp.
[DisallowMultipleComponent, RequireComponent(typeof(Rigidbody2D), typeof(PolygonCollider2D))]
public sealed class RampObstacle : Obstacle
{
    [SerializeField, HideInInspector] private Vector2[] upperSurface = new Vector2[0];
    public IReadOnlyList<Vector2> UpperSurface => upperSurface;
}

using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D))]
public class CarCollision : MonoBehaviour
{
    [SerializeField] private LevelSceneManager sceneManager;
    private Vehicle owner;

    private void Awake()
    {
        owner = GetComponentInParent<Vehicle>();
    }

    public void Initialize(LevelSceneManager manager, Vehicle vehicle)
    {
        sceneManager = manager;
        owner = vehicle;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (sceneManager != null)
            sceneManager.HandleFinishTrigger(other, owner);
    }
}

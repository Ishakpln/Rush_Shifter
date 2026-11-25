using UnityEngine;

public class Enemy : MonoBehaviour
{

    [SerializeField] protected float health = 100f;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    protected void takeDamage(float damage)
    {
        health -= damage;
        if (health <= 0f)
        {
            //dont implement this yet
            Destroy(gameObject);
        }
    }
}

using UnityEngine;

public class FootBallPhysics : MonoBehaviour
{
    public float pushForce = 3f;

    private Rigidbody rb;

      void Start()
    {
        rb = GetComponent<Rigidbody>();

    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            Vector3 direction = collision.transform.forward;
            direction.y = 0.2f;

            rb.AddForce(direction.normalized * pushForce, ForceMode.Impulse);
        }

    }
}
   
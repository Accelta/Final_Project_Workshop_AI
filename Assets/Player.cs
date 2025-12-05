using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class Player : MonoBehaviour
{
    public float moveSpeed = 5f;
    public float gravity = -9.81f;

    private CharacterController cc;
    private Vector3 velocity;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
    }

    void Update()
    {
        float x = Input.GetAxisRaw("Horizontal"); // A/D atau Left/Right
        float z = Input.GetAxisRaw("Vertical");   // W/S atau Up/Down

        Vector3 move = (transform.right * x + transform.forward * z).normalized;
        cc.Move(move * moveSpeed * Time.deltaTime);

        // gravity sederhana
        if (cc.isGrounded && velocity.y < 0) velocity.y = -2f;
        velocity.y += gravity * Time.deltaTime;
        cc.Move(velocity * Time.deltaTime);
    }
}

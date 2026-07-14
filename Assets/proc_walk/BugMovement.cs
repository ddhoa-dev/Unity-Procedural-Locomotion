using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class BugMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 3f;
    public float turnSpeed = 120f;

    private CharacterController controller;

    void Start()
    {
        // Tự động lấy component CharacterController
        controller = GetComponent<CharacterController>();
    }

    private float verticalVelocity;
    public float jumpForce = 5f;
    public float gravity = -9.81f;

    void Update()
    {
        float moveInput = Input.GetAxis("Vertical");
        float turnInput = Input.GetAxis("Horizontal");

        // 1. Xoay thân con bọ rùa
        transform.Rotate(0, turnInput * turnSpeed * Time.deltaTime, 0);

        // 2. Tính toán trọng lực và Nhảy
        if (controller.isGrounded)
        {
            verticalVelocity = -0.5f; // Ép nhẹ xuống đất khi đang đứng
            
            // Bấm Space để nhảy
            if (Input.GetKeyDown(KeyCode.Space))
            {
                verticalVelocity = jumpForce;
            }
        }
        else
        {
            // Rơi tự do theo trọng lực
            verticalVelocity += gravity * Time.deltaTime;
        }

        // 3. Di chuyển kết hợp tiến lùi và chiều cao Y
        Vector3 move = transform.forward * moveInput * moveSpeed;
        move.y = verticalVelocity;
        
        // Sử dụng Move thay vì SimpleMove để tự kiểm soát nhảy
        controller.Move(move * Time.deltaTime);
    }
}

using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("References")]
    public PlayerInput playerInput;

    [Header("Movement")]
    public float maxSpeed = 8f;
    public float acceleration = 3f;
    public float brakeDeceleration = 8f;
    [SerializeField, Range(.1f, 1f)] private float reverseSpeedMultiplier = .5f;

    [Header("Turning")]
    public float turnSpeed = 90f;

    private CharacterController characterController;
    private PlatformMotion platformMotion;
    private float currentSpeed;
    private float verticalVelocity;
    public float CurrentSpeed => currentSpeed;

    public float GetSpeedLimit(int direction) => Mathf.Max(0f, maxSpeed) *
        (direction < 0 ? reverseSpeedMultiplier : 1f);

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        platformMotion = GetComponent<PlatformMotion>();
    }

    private void Update()
    {
        if (playerInput == null) return;
        MovePlayer();
    }

    private void UpdateSpeed(float deltaTime)
    {
        float throttle = Mathf.Clamp01(playerInput.Throttle);
        float brake = Mathf.Clamp01(playerInput.Brake);
        int direction = playerInput.DriveDirection;
        if (brake > .01f)
        {
            currentSpeed = Mathf.MoveTowards(currentSpeed, 0f,
                brakeDeceleration * brake * deltaTime);
        }
        else if (currentSpeed * direction < 0f)
        {
            // Finish stopping before accelerating in the newly selected direction.
            currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, brakeDeceleration * deltaTime);
        }
        else
        {
            float targetSpeed = direction * throttle * GetSpeedLimit(direction);
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * deltaTime);
        }
    }

    private void MovePlayer()
    {
        UpdateSpeed(Time.deltaTime);
        float speedLimit = GetSpeedLimit(currentSpeed < 0f ? -1 : 1);
        float speedFactor = Mathf.Lerp(.35f, 1f,
            Mathf.Clamp01(Mathf.Abs(currentSpeed) / Mathf.Max(.1f, speedLimit)));
        transform.Rotate(0f, playerInput.Steering * turnSpeed * speedFactor * Time.deltaTime, 0f);

        if (characterController.isGrounded && verticalVelocity < 0f) verticalVelocity = -1f;
        verticalVelocity += Physics.gravity.y * Time.deltaTime;
        Vector3 horizontalVelocity = transform.forward * currentSpeed;
        platformMotion?.SetMovement(horizontalVelocity);
        characterController.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
    }
}

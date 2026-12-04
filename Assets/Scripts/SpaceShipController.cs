using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class SpaceShipController : MonoBehaviour
{
    [Header("Thrust")]
    [SerializeField] private float thrustForce = 25f;
    [SerializeField] private float reverseThrust = 12f;
    [SerializeField] private float maxSpeed = 60f;

    [Header("Rotation")]
    [SerializeField] private float pitchSpeed = 120f;
    [SerializeField] private float yawSpeed = 100f;
    [SerializeField] private float rollSpeed = 150f;

    [Header("Damping / Floatiness")]
    [SerializeField] private float linearDamping = 0.6f;   // drag on forward/back motion
    [SerializeField] private float angularDamping = 1.2f;  // drag on rotation
    [SerializeField] private float strafeDamping = 2.5f;   // extra drag sideways/up-down

    [Header("Input")]
    [SerializeField] private bool useMouseForYaw = true;

    private Rigidbody rb;
    private float pitchInput, yawInput, rollInput;
    private float thrustInput;
    private float strafeInput;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void Start()
    {
        if (rb != null)
        {
            rb.linearDamping = linearDamping;
            rb.angularDamping = angularDamping;
            rb.useGravity = false;
        }
    }

    private void Update()
    {
        // ---- Thrust (W = forward, S = reverse) ----
        float forward = Input.GetAxis("Vertical");   // W / S
        thrustInput = forward;

        // ---- Strafe (A / D) ----
        strafeInput = Input.GetAxis("Horizontal");    // A / D

        // ---- Roll (Q / E) ----
        rollInput = Input.GetAxis("Roll");            // Q / E

        // ---- Pitch (Up / Down arrows or mouse Y) ----
        pitchInput = Input.GetAxis("VerticalAlt");    // Up / Down arrows

        // ---- Yaw (Left / Right arrows or mouse X) ----
        if (useMouseForYaw)
            yawInput = Input.GetAxis("Mouse X");
        else
            yawInput = Input.GetAxis("HorizontalAlt"); // Left / Right arrows
    }

    private void FixedUpdate()
    {
        if (rb == null) return;

        HandleThrust();
        HandleStrafe(strafeInput);
        HandleRotation();
        ClampSpeed();
    }

    private void HandleThrust()
    {
        if (thrustInput > 0.01f)
        {
            // Forward thrust — apply along the ship's local forward axis
            Vector3 thrust = transform.forward * (thrustForce * thrustInput);
            rb.AddForce(thrust);
        }
        else if (thrustInput < -0.01f)
        {
            // Reverse thrust
            Vector3 reverse = -transform.forward * (reverseThrust * -thrustInput);
            rb.AddForce(reverse);
        }
        // When no input, linearDamping handles deceleration naturally.
    }

    private void HandleStrafe(float strafe)
    {
        if (strafe == 0f) return;
        // Strafe perpendicular to the ship's forward axis (local X)
        Vector3 strafeForce = transform.right * (thrustForce * 0.5f * strafe);
        rb.AddForce(strafeForce);
    }

    private void HandleRotation()
    {
        // Pitch (local X), Yaw (world Y), Roll (local Z)
        float pitch = pitchInput * pitchSpeed;
        float yaw = yawInput * yawSpeed;
        float roll = rollInput * rollSpeed;

        Quaternion pitchRot = Quaternion.AngleAxis(pitch * Time.fixedDeltaTime, transform.right);
        Quaternion yawRot = Quaternion.AngleAxis(yaw * Time.fixedDeltaTime, Vector3.up);
        Quaternion rollRot = Quaternion.AngleAxis(roll * Time.fixedDeltaTime, transform.forward);

        rb.MoveRotation(pitchRot * yawRot * rollRot * rb.rotation);
    }

    private void ClampSpeed()
    {
        Vector3 vel = rb.linearVelocity;
        float speed = vel.magnitude;
        if (speed > maxSpeed && speed > 0.0001f)
        {
            rb.linearVelocity = vel.normalized * maxSpeed;
        }
    }

    // ---- Public helpers for debugging / UI ----
    public float GetThrustInput() => thrustInput;
    public float GetSpeed() => rb != null ? rb.linearVelocity.magnitude : 0f;
}
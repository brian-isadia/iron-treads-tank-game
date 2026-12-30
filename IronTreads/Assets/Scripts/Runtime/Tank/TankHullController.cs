using UnityEngine;

namespace IronTreads.Runtime.Tank
{
    public enum HullSteeringMode
    {
        DirectionalAssist = 0,
        ClassicTankDrive = 1
    }

    /// <summary>
    /// Weighty Rigidbody tank hull movement with tread friction, force-driven acceleration,
    /// torque-driven hull traverse, and AI diamond-angling support. Uses Unity 6 linearVelocity APIs.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class TankHullController : MonoBehaviour
    {
        [Header("Steering")]
        public HullSteeringMode steeringMode = HullSteeringMode.DirectionalAssist;

        [Header("Tread Physics Stats")]
        public float maxMoveSpeed = 7.5f;
        public float reverseSpeedMultiplier = 0.58f;
        public float accelerationForce = 120f;
        public float hullTurnTorque = 65f;
        public float maxAngularSpeedRad = 1.9f;
        [Range(0f, 15f)] public float lateralTreadGrip = 8.5f;

        private Rigidbody _rb;
        private Vector2 _moveInput;
        private bool _holdHullAngleMode;
        private Vector3 _targetHullForward;

        public Rigidbody Body => _rb;
        public Vector3 LinearVelocity => _rb != null ? _rb.linearVelocity : Vector3.zero;
        public float CurrentSpeedNormalized => _rb != null && maxMoveSpeed > 0.01f
            ? Mathf.Clamp01(_rb.linearVelocity.magnitude / maxMoveSpeed)
            : 0f;
        public float TurnLoadNormalized => _rb != null && maxAngularSpeedRad > 0.01f
            ? Mathf.Clamp01(Mathf.Abs(_rb.angularVelocity.y) / maxAngularSpeedRad)
            : 0f;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.useGravity = false;
            _rb.linearDamping = 2.6f;
            _rb.angularDamping = 4.8f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            _rb.constraints = RigidbodyConstraints.FreezePositionY
                | RigidbodyConstraints.FreezeRotationX
                | RigidbodyConstraints.FreezeRotationZ;
        }

        public void ApplyStats(float speed, float accelForce, float turnTorque)
        {
            maxMoveSpeed = speed;
            accelerationForce = accelForce;
            hullTurnTorque = turnTorque;
        }

        /// <summary>
        /// Sets movement intent sampled during Update (applied physically in FixedUpdate).
        /// </summary>
        public void SetMoveInput(Vector2 moveAxis)
        {
            _holdHullAngleMode = false;
            _moveInput = Vector2.ClampMagnitude(moveAxis, 1f);
        }

        /// <summary>
        /// Holds hull position while rotating hull toward a desired facing (used by AI diamond armor angling).
        /// </summary>
        public void SetHoldHullAngle(Vector3 desiredForward)
        {
            _moveInput = Vector2.zero;
            desiredForward.y = 0f;
            if (desiredForward.sqrMagnitude > 0.001f)
            {
                _holdHullAngleMode = true;
                _targetHullForward = desiredForward.normalized;
            }
        }

        public void StopImmediately()
        {
            _moveInput = Vector2.zero;
            _holdHullAngleMode = false;
            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
        }

        private void FixedUpdate()
        {
            if (_rb == null)
            {
                return;
            }

            float throttle = 0f;
            float turnCommand = 0f;

            if (_holdHullAngleMode)
            {
                float signedAngle = Vector3.SignedAngle(transform.forward, _targetHullForward, Vector3.up);
                turnCommand = Mathf.Clamp(signedAngle / 28f, -1f, 1f);
            }
            else if (steeringMode == HullSteeringMode.ClassicTankDrive)
            {
                throttle = _moveInput.y;
                turnCommand = _moveInput.x;
            }
            else if (_moveInput.sqrMagnitude > 0.01f)
            {
                // World-planar directional assist: intuitive on mobile thumbsticks while keeping heavy hull turning
                Vector3 desiredDir = new Vector3(_moveInput.x, 0f, _moveInput.y).normalized;
                float inputMag = _moveInput.magnitude;
                float signedAngle = Vector3.SignedAngle(transform.forward, desiredDir, Vector3.up);

                // Reverse smoothly when desired direction is directly behind the hull
                if (Mathf.Abs(signedAngle) > 125f)
                {
                    float reverseAngle = Vector3.SignedAngle(-transform.forward, desiredDir, Vector3.up);
                    turnCommand = Mathf.Clamp(reverseAngle / 40f, -1f, 1f);
                    float alignment = Mathf.Clamp01(Vector3.Dot(-transform.forward, desiredDir));
                    throttle = -inputMag * alignment;
                }
                else
                {
                    turnCommand = Mathf.Clamp(signedAngle / 40f, -1f, 1f);
                    float alignment = Mathf.Clamp01(Vector3.Dot(transform.forward, desiredDir));
                    throttle = inputMag * Mathf.Lerp(0.25f, 1f, alignment);
                }
            }

            ApplyTreadForces(throttle, turnCommand);
        }

        private void ApplyTreadForces(float throttle, float turnCommand)
        {
            float forwardLimit = throttle >= 0f ? maxMoveSpeed : maxMoveSpeed * reverseSpeedMultiplier;
            float currentForwardSpeed = Vector3.Dot(_rb.linearVelocity, transform.forward);

            if (Mathf.Abs(throttle) > 0.01f && Mathf.Abs(currentForwardSpeed) < forwardLimit)
            {
                _rb.AddForce(transform.forward * (throttle * accelerationForce), ForceMode.Force);
            }

            if (Mathf.Abs(turnCommand) > 0.01f)
            {
                _rb.AddTorque(Vector3.up * (turnCommand * hullTurnTorque), ForceMode.Force);
            }

            // Clamp max angular speed so heavy hulls never spin uncontrollably
            Vector3 angVel = _rb.angularVelocity;
            angVel.y = Mathf.Clamp(angVel.y, -maxAngularSpeedRad, maxAngularSpeedRad);
            _rb.angularVelocity = angVel;

            // Cancel lateral slip so steel treads bite into dirt/mud instead of drifting sideways
            Vector3 vel = _rb.linearVelocity;
            Vector3 lateralVel = Vector3.Project(vel, transform.right);
            _rb.AddForce(-lateralVel * lateralTreadGrip, ForceMode.Acceleration);

            // Clamp planar speed
            Vector3 planarVel = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
            if (planarVel.magnitude > maxMoveSpeed)
            {
                planarVel = planarVel.normalized * maxMoveSpeed;
                _rb.linearVelocity = new Vector3(planarVel.x, 0f, planarVel.z);
            }
        }
    }
}

using UnityEngine;
using UnityEngine.InputSystem; // <-- 1. Import the New Input System

/// <summary>
/// A simple free-camera controller for smooth mouse-look and WASD + Scroll movement.
/// This version uses the NEW Unity Input System.
/// Attach this component to your Main Camera.
/// </summary>
public class FreecamController : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Assign the GameController object that has the PlanetZoomController script.")]
    [SerializeField] private PlanetZoomController planetZoomController;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5.0f;
    [SerializeField] private float zoomSpeed = 20.0f;
    [SerializeField] private float moveSmoothTime = 0.1f;

    [Header("Rotation")]
    [SerializeField] private float lookSpeed = 2.0f;
    [SerializeField] private float rotationSmoothTime = 0.05f;
    
    [Tooltip("This scales mouse delta, which is in pixels. Adjust if mouse look is too fast/slow.")]
    [SerializeField] private float mouseSensitivity = 0.1f;
    
    [Tooltip("This scales mouse scroll, which is in large units. Adjust if zoom is too fast/slow.")]
    [SerializeField] private float scrollSensitivity = 0.001f;


    // Internal state
    private float rotationX = 0.0f;
    private float rotationY = 0.0f;
    private Quaternion targetRotation;
    private Quaternion currentRotationVelocity;

    private Vector3 targetMovePosition;
    private Vector3 currentMoveVelocity;
    
    /// <summary>
    /// Syncs the controller's internal state to the camera's current transform.
    /// Call this when enabling the controller.
    /// </summary>
    private void SyncStateToTransform()
    {
        targetMovePosition = transform.position;
        targetRotation = transform.rotation;
        
        Vector3 angles = transform.eulerAngles;
        rotationY = angles.y;
        rotationX = angles.x;
    }

    void OnEnable()
    {
        // When enabled, sync to the camera's current position/rotation
        SyncStateToTransform();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void OnDisable()
    {
        // Reset velocity when disabled
        currentMoveVelocity = Vector3.zero;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Update()
    {
        // --- 0. Check for necessary devices ---
        if (Keyboard.current == null || Mouse.current == null)
        {
            return; // No input devices found
        }

        // --- NEW: Check for exit shortcut ---
        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (planetZoomController != null)
            {
                // This will call the public ToggleFreecam method, which
                // in turn disables this script.
                planetZoomController.ToggleFreecam();
                return; // Stop processing input for this frame
            }
            else
            {
                Debug.LogWarning("Escape key pressed, but PlanetZoomController reference is not set on FreecamController.");
            }
        }

        // --- 1. Handle Rotation ---
        // Only rotate when right-mouse button is held down
        if (Mouse.current.rightButton.isPressed)
        {
            // Get mouse delta
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();
            rotationY += mouseDelta.x * lookSpeed * mouseSensitivity;
            rotationX -= mouseDelta.y * lookSpeed * mouseSensitivity;
            rotationX = Mathf.Clamp(rotationX, -90, 90);

            targetRotation = Quaternion.Euler(rotationX, rotationY, 0);
        }
        
        // --- 2. Handle Movement ---
        
        // Get scroll wheel input
        float scroll = Mouse.current.scroll.y.ReadValue() * scrollSensitivity;
        
        // Get WASD input
        Vector2 moveInputVec = Vector2.zero;
        if (Keyboard.current.wKey.isPressed) moveInputVec.y += 1;
        if (Keyboard.current.sKey.isPressed) moveInputVec.y -= 1;
        if (Keyboard.current.aKey.isPressed) moveInputVec.x -= 1;
        if (Keyboard.current.dKey.isPressed) moveInputVec.x += 1;
        
        Vector3 moveInput = new Vector3(moveInputVec.x, 0, moveInputVec.y).normalized;
        
        // Combine inputs relative to camera's orientation
        Vector3 moveDelta = (transform.forward * moveInput.z + transform.right * moveInput.x) * moveSpeed * Time.deltaTime;
        Vector3 zoomDelta = transform.forward * scroll * zoomSpeed * 100f * Time.deltaTime; 

        // Update the target position
        targetMovePosition += moveDelta + zoomDelta;

        // --- 3. Apply Smoothing ---
        
        // Smoothly move position
        transform.position = Vector3.SmoothDamp(transform.position, targetMovePosition, ref currentMoveVelocity, moveSmoothTime);
        
        // Smoothly interpolate rotation
        transform.rotation = SmoothDampQuaternion(transform.rotation, targetRotation, ref currentRotationVelocity, rotationSmoothTime);
    }
    
    /// <summary>
    /// A helper function to smoothly damp a quaternion.
    /// </summary>
    private Quaternion SmoothDampQuaternion(Quaternion current, Quaternion target, ref Quaternion deriv, float time)
    {
        if (Time.deltaTime < Mathf.Epsilon) return current;
        // Account for double-cover
        var dot = Quaternion.Dot(current, target);
        var multi = dot > 0f ? 1f : -1f;
        target.x *= multi;
        target.y *= multi;
        target.z *= multi;
        target.w *= multi;
        // SmoothDamp
        var result = new Vector4(
            Mathf.SmoothDamp(current.x, target.x, ref deriv.x, time),
            Mathf.SmoothDamp(current.y, target.y, ref deriv.y, time),
            Mathf.SmoothDamp(current.z, target.z, ref deriv.z, time),
            Mathf.SmoothDamp(current.w, target.w, ref deriv.w, time)
        ).normalized;
        
        // Derive the velocity
        var derivError = result - new Vector4(current.x, current.y, current.z, current.w);
        deriv.x = derivError.x / Time.deltaTime;
        deriv.y = derivError.y / Time.deltaTime;
        deriv.z = derivError.z / Time.deltaTime;
        deriv.w = derivError.w / Time.deltaTime;

        return new Quaternion(result.x, result.y, result.z, result.w);
    }
}


using UnityEngine;

public class VisualSmoother : MonoBehaviour
{
    private Transform _logicTarget;
    private Vector3 _lastPhysicsPos;
    private Quaternion _lastPhysicsRot;

    [Header("Smoothing Settings")]
    [SerializeField] private float posSmooth = 20f;
    [SerializeField] private float rotSmooth = 15f;

    private Animator _anim;

    void Awake()
    {
        _anim = GetComponentInChildren<Animator>();
    }

    // Đây là phương thức bị thiếu
    public void Initialize(Transform target)
    {
        _logicTarget = target;

        // Khởi tạo vị trí ban đầu bằng vị trí của cha (Root)
        _lastPhysicsPos = target.position;
        _lastPhysicsRot = target.rotation;

        // Đặt vị trí cục bộ của Visual về 0 để khớp với cha
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
    }

    void LateUpdate()
    {
        if (_logicTarget == null) return;

        // 1. Thuật toán "Tách biệt tọa độ":
        // Chúng ta lấy vị trí hiện tại của Visual (thế giới) và di chuyển mượt về vị trí cha (thế giới)
        _lastPhysicsPos = Vector3.Lerp(_lastPhysicsPos, _logicTarget.position, Time.deltaTime * posSmooth);
        _lastPhysicsRot = Quaternion.Slerp(_lastPhysicsRot, _logicTarget.rotation, Time.deltaTime * rotSmooth);

        // 2. Ghi đè vị trí World để khử cú giật của cha
        transform.position = _lastPhysicsPos;
        transform.rotation = _lastPhysicsRot;

        // 3. Cập nhật Animation dựa trên vận tốc từ Controller
        if (_anim != null)
        {
            var controller = _logicTarget.GetComponent<PlayerOnlineController>();
            if (controller != null)
            {
                Vector3 vel = controller.GetVelocity();
                float speed = new Vector3(vel.x, 0, vel.z).magnitude;
                _anim.SetFloat("Speed", speed);
            }
        }
    }
}
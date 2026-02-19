using Unity.Netcode;
using UnityEngine;
using System.Collections.Generic;

public struct InputPayload : INetworkSerializable
{
    public int tick;
    public Vector3 inputVector;
    public bool jumpPressed;
    public Quaternion rotation; // THÊM DÒNG NÀY
    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref tick);
        serializer.SerializeValue(ref inputVector);
        serializer.SerializeValue(ref jumpPressed);
        serializer.SerializeValue(ref rotation);
    }
}

public struct StatePayload : INetworkSerializable
{
    public int tick;
    public Vector3 position;
    public Vector3 velocity;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref tick);
        serializer.SerializeValue(ref position);
        serializer.SerializeValue(ref velocity);
    }
}

public class PlayerOnlineController : NetworkBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 7f;
    public float gravity = -20f;
    public float jumpHeight = 2f;

    [Header("Kinematic Settings")]
    public float skinWidth = 0.015f;
    public int maxBounces = 3;

    // Component References
    private CapsuleCollider _col;
    private VisualSmoother _visual; // Script nằm ở object con

    // Physics State
    private Vector3 _velocity;
    private bool _isGrounded;

    // Netcode Variables
    private NetworkVariable<StatePayload> lastServerState = new NetworkVariable<StatePayload>(
            new StatePayload(), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private NetworkVariable<Vector3> netPosition = new NetworkVariable<Vector3>(
        Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private NetworkVariable<Quaternion> netRotation = new NetworkVariable<Quaternion>(
        Quaternion.identity, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private NetworkVariable<Vector3> netVelocity = new NetworkVariable<Vector3>(
        writePerm: NetworkVariableWritePermission.Server);

    private float timer;
    private int currentTick;
    private const float TICK_RATE = 30f;
    private float minTimeBetweenTicks;

    // Buffers lưu lịch sử
    private List<InputPayload> inputBuffer = new List<InputPayload>();
    private List<StatePayload> stateBuffer = new List<StatePayload>();
    private PlayerCamera _playerCamera;
    void Awake()
    {
        _col = GetComponent<CapsuleCollider>();
        _playerCamera = GetComponentInChildren<PlayerCamera>();
        minTimeBetweenTicks = 1f / TICK_RATE;
    }

    public override void OnNetworkSpawn()
    {
        // Kiểm tra _col trước khi dùng
        if (_col == null) _col = GetComponent<CapsuleCollider>();

        _visual = GetComponentInChildren<VisualSmoother>();

        if (_visual != null)
        {
            _visual.Initialize(this.transform);
        }

        if (IsOwner)
        {
            inputBuffer.Clear();
            stateBuffer.Clear();
            currentTick = 0; // Reset tick
        }
    }
    void Update()
    {
        if (!IsSpawned) return;

        if (IsOwner)
        {
            timer += Time.deltaTime;
            while (timer >= minTimeBetweenTicks)
            {
                HandleTick();
                timer -= minTimeBetweenTicks;
            }
        }
        else
        {
            // Đồng bộ cho các Client khác (Proxy)
            transform.position = Vector3.Lerp(transform.position, netPosition.Value, Time.deltaTime * 30f);
            transform.rotation = Quaternion.Slerp(transform.rotation, netRotation.Value, Time.deltaTime * 15f);
        }
    }

    void HandleTick()
    {
        if (!IsOwner) return;
        currentTick++;

        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");
        Vector3 rawInput = new Vector3(horizontal, 0, vertical).normalized;

        // 3. CHUYỂN ĐỔI: Sử dụng hướng của chính Object này (vì nó đã xoay Y theo chuột)
        // transform.forward lúc này là hướng mặt của nhân vật
        Vector3 worldDirection = (transform.right * rawInput.x + transform.forward * rawInput.z).normalized;

        // 1. Thu thập Input từ Owner
        InputPayload inputPayload = new InputPayload()
        {
            tick = currentTick,
            inputVector = worldDirection,
            jumpPressed = Input.GetButton("Jump"),
            rotation = transform.rotation 
        };

        // 2. Client Prediction (Dự đoán)
        inputBuffer.Add(inputPayload);
        ExecuteMovement(inputPayload, minTimeBetweenTicks);

        // Lưu trạng thái vừa dự đoán vào Buffer
        stateBuffer.Add(new StatePayload()
        {
            tick = currentTick,
            position = transform.position,
            velocity = _velocity
        });

        // 3. Gửi Input lên Server
        MoveServerRpc(inputPayload);

        // 4. Kiểm tra và sửa sai từ Server
        CheckServerReconciliation();
    }
    [ServerRpc]
    void MoveServerRpc(InputPayload input)
    {
        // NẾU SERVER CŨNG LÀ CHỦ SỞ HỮU (MÁY HOST)
        // Thì nó đã di chuyển trong HandleTick rồi, không được di chuyển lại ở đây nữa.
        if (!IsOwner)
        {
            transform.rotation = input.rotation;
            ExecuteMovement(input, minTimeBetweenTicks);
        }

        // Server vẫn phải cập nhật các biến NetworkVariable để đồng bộ cho các Client khác
        netPosition.Value = transform.position;
        netRotation.Value = transform.rotation;
        netVelocity.Value = _velocity;
        lastServerState.Value = new StatePayload()
        {
            tick = input.tick,
            position = transform.position,
            velocity = _velocity
        };
    }

    void ExecuteMovement(InputPayload input, float deltaTime)
    {
        // 1. Kiểm tra Ground tại vị trí HIỆN TẠI (Trước khi di chuyển)
        // Dùng CheckGrounded cập nhật vào biến _isGrounded (biến dùng chung)
        CheckGrounded();

        // 2. Xử lý Trọng lực và Nhảy
        if (_isGrounded)
        {
            if (input.jumpPressed)
            {
                // Công thức vật lý chuẩn: v = sqrt(2 * h * g)
                float totalGravity = Mathf.Abs(Physics.gravity.y * gravity);
                _velocity.y = Mathf.Sqrt(2f * jumpHeight * totalGravity);
                _isGrounded = false; // Thoát ground ngay để ko bị dính frame sau
            }
            else if (_velocity.y < 0)
            {
                _velocity.y = 0f; // Ép nhân vật xuống sàn để tránh trạng thái lơ lửng
            }
        }
        else
        {
            // Áp dụng trọng lực khi đang trên không
            _velocity.y += Physics.gravity.y * -gravity * deltaTime;
        }

        // 3. Tính toán vận tốc ngang
        Vector3 moveInput = input.inputVector * moveSpeed;

        // Gộp vận tốc: X, Z từ input, Y từ trọng lực/nhảy
        Vector3 combinedVelocity = new Vector3(moveInput.x, _velocity.y, moveInput.z);
        _velocity = combinedVelocity;
        // 4. DI CHUYỂN (Chỉ dùng CalculateKinematicMove, BỎ transform.Translate)
        // Gán trực tiếp vào position để Netcode kiểm soát chính xác
        transform.position = CalculateKinematicMove(combinedVelocity, deltaTime);
        //// 5. Xoay nhân vật
        //if (input.inputVector != Vector3.zero)
        //{
        //    transform.rotation = Quaternion.LookRotation(input.inputVector);
        //}
    }

    // THUẬT TOÁN KINEMATIC TRƯỢT TƯỜNG
    Vector3 CalculateKinematicMove(Vector3 velocity, float deltaTime)
    {
        Vector3 displacement = velocity * deltaTime;
        Vector3 currentPos = transform.position;

        for (int i = 0; i < maxBounces; i++)
        {
            float distance = displacement.magnitude;
            if (distance <= 0.0001f) break;

            Vector3 p1 = currentPos + _col.center + Vector3.up * (-_col.height * 0.5f + _col.radius);
            Vector3 p2 = currentPos + _col.center + Vector3.down * (-_col.height * 0.5f + _col.radius);

            if (Physics.CapsuleCast(p1, p2, _col.radius, displacement.normalized, out RaycastHit hit, distance + skinWidth))
            {
                float safeDistance = Mathf.Max(0, hit.distance - skinWidth);
                currentPos += displacement.normalized * safeDistance;

                // Tính vector trượt
                displacement = Vector3.ProjectOnPlane(displacement.normalized * (distance - safeDistance), hit.normal);
            }
            else
            {
                currentPos += displacement;
                break;
            }
        }
        return currentPos;
    }

    void CheckServerReconciliation()
    {
        StatePayload serverState = lastServerState.Value;
        if (serverState.tick == 0) return;

        // Tìm trong buffer xem tại tick đó mình đang ở đâu
        StatePayload localState = stateBuffer.Find(s => s.tick == serverState.tick);

        if (localState.tick != 0 && Vector3.Distance(localState.position, serverState.position) > 0.1f)
        {
            // SAI LỆCH QUÁ LỚN -> QUAY NGƯỢC THỜI GIAN
            transform.position = serverState.position;
            _velocity = serverState.velocity;

            // Xóa các state cũ và Replay lại từ thời điểm sai
            int index = inputBuffer.FindIndex(i => i.tick == serverState.tick);
            if (index != -1)
            {
                inputBuffer.RemoveRange(0, index);
                stateBuffer.RemoveRange(0, index);

                foreach (var input in inputBuffer)
                {
                    ExecuteMovement(input, minTimeBetweenTicks);
                }
            }
        }

        // Dọn dẹp buffer cũ để tránh tốn RAM
        if (inputBuffer.Count > 120)
        { // Giữ khoảng 4 giây dữ liệu
            inputBuffer.RemoveAt(0);
            stateBuffer.RemoveAt(0);
        }
    }

    [SerializeField] private float rayDistance = 0.2f; // Khoảng cách rất ngắn từ đáy nhân vật
    [SerializeField] private LayerMask groundMask;
    public Transform checkPos;
    void CheckGrounded()
    {
        // Bắn tia từ vị trí ngay trên sàn một chút (0.1f) để tránh hụt sàn
        var colsize = GetComponent<CapsuleCollider>().height;
        Vector3 origin = checkPos.position ;

        _isGrounded = Physics.Raycast(origin, Vector3.down, rayDistance, groundMask);

        // Vẽ Debug để bạn thấy tia bắn ra trong Scene view
        Debug.DrawRay(origin, Vector3.down * rayDistance, _isGrounded ? Color.green : Color.red);
    }
    public Vector3 GetVelocity()
    {
        return IsOwner ? _velocity : netVelocity.Value;
    }
}
using Unity.Netcode;
using UnityEngine;

public class PlayerCamera : NetworkBehaviour
{
    [Header("Settings")]
    [SerializeField] private float _mouseSensitivity = 2f;
    [SerializeField] private Transform _playerBody;
    [SerializeField] private GameObject _headObject;
    [SerializeField] private AudioListener _audioListener;

    private float _xRotation = 0f;

    public override void OnNetworkSpawn()
    {

        int localLayer = LayerMask.NameToLayer("LocalBody");
        int remoteLayer = LayerMask.NameToLayer("RemotePlayer");
        if (IsOwner)
        {
            GetComponent<Camera>().enabled = true;
            if (_audioListener != null) _audioListener.enabled = true;
            GetComponent<Camera>().tag = "MainCamera";
            int ignoreLayer = LayerMask.NameToLayer("LocalBody");
            if (ignoreLayer != -1)
            {
                GetComponent<Camera>().cullingMask &= ~(1 << ignoreLayer);
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            SetLayerRecursive(_headObject, localLayer);
        }
        else
        {
            GetComponent<Camera>().enabled = false;
            if (_audioListener != null) _audioListener.enabled = false;
            this.enabled = false;
            SetLayerRecursive(_headObject, remoteLayer);

        }
    }
    private void SetLayerRecursive(GameObject obj, int newLayer)
    {
        obj.layer = newLayer;
        foreach (Transform child in obj.transform)
        {
            SetLayerRecursive(child.gameObject, newLayer);
        }
    }
    // Chuyển logic từ Update sang một hàm Public để PlayerOnlineController điều khiển
    public void UpdateRotation()
    {
        if (!IsOwner) return;

        float mouseX = Input.GetAxis("Mouse X") * _mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * _mouseSensitivity;

        _xRotation -= mouseY;
        _xRotation = Mathf.Clamp(_xRotation, -90f, 90f);
        transform.localRotation = Quaternion.Euler(_xRotation, 0f, 0f);

        // Xoay thân nhân vật
        _playerBody.Rotate(Vector3.up * mouseX);
    }
    private void Update()
    {
        UpdateRotation();
    }
    //void Update()
    //{
    //    // OnNetworkSpawn đã tắt script nếu không phải Owner, 
    //    // nhưng check lại cho chắc chắn trong môi trường Netcode
    //    if (!IsOwner) return;

    //    float mouseX = Input.GetAxis("Mouse X") * _mouseSensitivity;
    //    float mouseY = Input.GetAxis("Mouse Y") * _mouseSensitivity;

    //    // Xoay Camera lên xuống (trục X) - Lưu cục bộ trên máy Local
    //    _xRotation -= mouseY;
    //    _xRotation = Mathf.Clamp(_xRotation, -90f, 90f);
    //    transform.localRotation = Quaternion.Euler(_xRotation, 0f, 0f);

    //    // Xoay thân nhân vật sang trái phải (trục Y)
    //    // Khi xoay _playerBody, vì Camera là con nên nó sẽ xoay theo
    //    _playerBody.Rotate(Vector3.up * mouseX);
    //}
}
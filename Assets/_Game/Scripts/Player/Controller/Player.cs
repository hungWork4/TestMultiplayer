using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.VisualScripting;
using UnityEngine;

public class Player : NetworkBehaviour
{
    public float speed = 5f;
    //private Vector3 lastDir;
    private Animator anim;
    private void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        transform.forward = new Vector3(0, 0, 1);
    }
    void Update()
    {
        if (IsOwner)
        {
            Vector3 InputVec = Vector3.zero;
            // Kiểm tra từng phím cụ thể
            if (Input.GetKey(KeyCode.W))
            {
                InputVec += new Vector3(0, 0, 1);
            }
            if (Input.GetKey(KeyCode.S))
            {
                InputVec -= new Vector3(0, 0, 1);
            }
            if (Input.GetKey(KeyCode.A))
            {
                InputVec -= new Vector3(1, 0, 0);
            }
            if (Input.GetKey(KeyCode.D))
            {
                InputVec += new Vector3(1, 0, 0);
            }
            if (InputVec.magnitude > 0)
            {
                InputVec = InputVec.normalized;
            }
            anim.SetBool("IsWalking", InputVec != Vector3.zero);
            Vector3 moveDir = InputVec;
            transform.position += moveDir * speed * Time.deltaTime;
            transform.forward = Vector3.Slerp(transform.forward, moveDir, Time.deltaTime * 10);
            //transform.forward = lastDir;
        }
    }

}

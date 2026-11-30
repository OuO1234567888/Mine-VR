using UnityEngine;
using UnityEngine.InputSystem; // 必須引用 InputSystem 命名空間

public class PlayerController : MonoBehaviour
{
    public float moveSpeed = 5f;
    private Vector2 moveInput;

    // 1. 接收「移動」（左搖桿 Vector2 數值）
    public void OnMove(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();
    }

    // 2. 接收「跳躍」（按鍵觸發）
    public void OnJump(InputAction.CallbackContext context)
    {
        // 確保只在「按下的瞬間」觸發一次，避免按住或放開時重複執行
        if (context.performed)
        {
            Debug.Log("玩家按下跳躍鍵！");
            // 這裡寫入跳躍邏輯，例如：rb.AddForce(...)
        }
    }

    // 3. 在 Update 中持續處理移動
    void Update()
    {
        Vector3 movement = new Vector3(moveInput.x, 0f, moveInput.y);
        transform.Translate(movement * moveSpeed * Time.deltaTime);
    }
}

using UnityEngine;

public class ThirdPersonAudioListener : MonoBehaviour
{
    [Header("追従ターゲット")]
    [SerializeField] private Transform player;
    [SerializeField] private Transform cameraTransform;

    [Header("位置の微調整")]
    [Tooltip("プレイヤーの足元からの高さオフセット（頭・耳付近に合わせる）")]
    [SerializeField] private Vector3 playerOffset = new Vector3(0f, 1.5f, 0f);

    [Tooltip("0 = 完全にプレイヤー位置 / 1 = 完全にカメラ位置（0〜0.3程度が推奨）")]
    [Range(0f, 1f)]
    [SerializeField] private float cameraBlend = 0f;

    private void Awake()
    {
        // 未設定の場合は自動でMain Cameraを取得
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    private void LateUpdate()
    {
        if (player == null || cameraTransform == null) return;

        // 位置：プレイヤーの頭付近（またはカメラとの中間点）に同期
        Vector3 targetPos = player.position + playerOffset;
        transform.position = Vector3.Lerp(targetPos, cameraTransform.position, cameraBlend);

        // 回転：カメラの向きに同期（画面上の左右と音の左右を一致させる）
        transform.rotation = cameraTransform.rotation;
    }
}
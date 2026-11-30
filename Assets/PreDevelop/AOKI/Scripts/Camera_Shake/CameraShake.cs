using System.Collections;
using UnityEngine;

// Cinemachine のカメラ位置計算が終わった「一番最後」に実行させるための属性
[DefaultExecutionOrder(9999)]
public class CameraShake : MonoBehaviour
{
    [Header("対象のカメラ")]
    [SerializeField] private Transform cameraTransform;

    [Header("設定")]
    [SerializeField] private float maxMagnitude = 2.0f; // 加算時の上限
    [SerializeField] private bool useUnscaledTime = true; // ヒットストップ中も揺らすか

    /// <summary>
    /// 前フレームで適応したワールド移動量
    /// </summary>
    private Vector3 lastAppliedOffset;

    /// <summary>
    /// 現在実行中の揺れコルーチン
    /// </summary>
    private Coroutine shakeCoroutine;

    /// <summary>
    /// 現在の揺れの継続時間
    /// </summary>
    private float currentDuration;

    /// <summary>
    /// 現在の揺れの振れ幅
    /// </summary>
    private float currentMagnitude;

    /// <summary>
    /// 揺れ開始からの経過時間
    /// </summary>
    private float elapsedTime;

    /// <summary>
    /// 現在のフレームでカメラに適用する揺れオフセット量
    /// </summary>
    private Vector3 currentOffset;


    private void Awake()
    {
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    /// <summary>
    /// カメラ振動を実行します
    /// </summary>
    /// <param name="duration">振動の秒数</param>
    /// <param name="magnitude">振動の振れ幅</param>
    /// <param name="overwrite">true: 上書きしてリセット / false: 加算して時間延長</param>
    public void Shake(float duration, float magnitude, bool overwrite = false)
    {
        Debug.Log($"Shake実行: 秒数={duration}s, 振れ幅={magnitude}, 上書き={overwrite}");

        if (overwrite || shakeCoroutine == null)
        {
            if (shakeCoroutine != null)
            {
                StopCoroutine(shakeCoroutine);
            }

            shakeCoroutine = StartCoroutine(DoShake(duration, magnitude));
        }
        else
        {
            // 上書きしない場合：振れ幅を加算し、残り時間を延長
            currentMagnitude += magnitude;
            currentMagnitude = Mathf.Min(currentMagnitude + magnitude, maxMagnitude);
            currentDuration = Mathf.Max(currentDuration, elapsedTime + duration);
        }
    }

    /// <summary>
    /// 振動を即座に強制停止します
    /// </summary>
    public void StopShake()
    {
        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
            shakeCoroutine = null;
        }
        currentOffset = Vector3.zero;
    }

    /// <summary>
    /// カメラを振動させる処理
    /// </summary>
    /// <param name="duration"></param>
    /// <param name="magnitude"></param>
    /// <returns></returns>
    private IEnumerator DoShake(float duration, float magnitude)
    {
        currentDuration = duration;
        currentMagnitude = magnitude;
        elapsedTime = 0f;

        while (elapsedTime < currentDuration)
        {
            // 時間経過に伴う減衰率（1.0 -> 0.0）
            float damper = 1.0f - (elapsedTime / currentDuration);
            Vector2 randomCircle = Random.insideUnitCircle * (currentMagnitude * damper);

            // 揺れオフセット量を更新
            currentOffset = new Vector3(randomCircle.x, randomCircle.y, 0f);

            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            elapsedTime += dt;

            elapsedTime += Time.deltaTime;
            yield return null;
        }

        currentOffset = Vector3.zero;
        shakeCoroutine = null;
    }

    // CinemachineBrain などの全カメラ追従処理が終わった「後」に呼ばれる
    private void LateUpdate()
    {
        if (cameraTransform == null) return;

        // まず前フレームで加算した分を元に戻す
        ResetAppliedOffset();

        // 今回の揺れを適用し、移動量を記録する
        if (currentOffset != Vector3.zero)
        {
            lastAppliedOffset = cameraTransform.right * currentOffset.x + cameraTransform.up * currentOffset.y;
            cameraTransform.position += lastAppliedOffset;
        }
    }

    /// <summary>
    /// 振動したカメラを元に戻す処理
    /// </summary>
    private void ResetAppliedOffset()
    {
        if (lastAppliedOffset != Vector3.zero && cameraTransform != null)
        {
            cameraTransform.position -= lastAppliedOffset;
            lastAppliedOffset = Vector3.zero;
        }
    }
}
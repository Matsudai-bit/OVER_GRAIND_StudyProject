using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Events;
using UnityEngine.UI;

public class ConfigSelectParamater : MonoBehaviour
{
    // 上下判定のしきい値
    private const float NAVIGATE_THRESHOLD = 0.75f;

    // 何の値かを格納する
    [SerializeField]
    private string m_paramaterName = "null";
    // テキストコンポーネント
    [SerializeField]
    private TextMeshProUGUI m_paramaterText;

    // 何の値かを格納する
    [SerializeField]
    private string[] m_selectName;
    // テキストコンポーネント
    [SerializeField]
    private TextMeshProUGUI m_selectText;

    // 初期の値
    [SerializeField]
    private int m_defaultValue = 0;

    // パラメータ変更時に呼び出す関数
    [SerializeField]
    private UnityEngine.Events.UnityEvent<string> m_handleParameterChange;

    //セーブデータ保存用のイベント(数値)
    [SerializeField]
    private UnityEvent<int> m_handleIndexChange;

    [Header("矢印画像")]
    // 左矢印画像コンポーネント
    [SerializeField]
    private Image m_leftArrowImage;
    // 右矢印画像コンポーネント
    [SerializeField]
    private Image m_rightArrowImage;

    // 通常時左矢印画像
    [SerializeField]
    private Sprite m_defaultLeftArrow;
    // クリック時左矢印画像
    [SerializeField]
    private Sprite m_OnClickLeftArrow;
    // 通常時右矢印画像
    [SerializeField]
    private Sprite m_defaultRightArrow;
    // 通常時左矢印画像
    [SerializeField]
    private Sprite m_OnClickRightArrow;

    [Header("矢印の押下演出")]
    [SerializeField]
    private float m_arrowPressDuration = 0.1f;

    private Coroutine m_leftArrowRoutine;
    private Coroutine m_rightArrowRoutine;

    [Header("入力判定関連")]
    // 上キーが押される判定
    [SerializeField]
    private InputActionReference m_navigateActionRef;
    // 前フレームからのスティック移動距離
    private Vector2 m_previousNav = Vector2.zero;

    // 値の変更状態を固定・解除の有無
    private bool m_isLocked = true;

    private void OnEnable()
    {
        if (m_navigateActionRef == null)
        {
            Debug.LogWarning($"{gameObject.name}: {m_navigateActionRef} が設定されていません。Inspectorで割り当ててください。", this);
            return;
        }

        // 有効にする
        //m_navigateActionRef?.action.Enable();
    }

    private void OnDisable()
    {
        m_leftArrowRoutine = null;
        m_rightArrowRoutine = null;

        if (m_leftArrowImage != null && m_defaultLeftArrow != null)
        {
            m_leftArrowImage.sprite = m_defaultLeftArrow;
        }
        if (m_rightArrowImage != null && m_defaultRightArrow != null)
        {
            m_rightArrowImage.sprite = m_defaultRightArrow;
        }
    }

    private void Start()
    {
        // 配列が空、または初期値が範囲外の場合に備えてクランプする
        if (m_selectText == null || m_selectName.Length == 0)
        {
            Debug.LogError($"{name}: m_selectTexture が未設定です", this);
            return;
        }

        // 表示するテクスチャの初期化
        m_paramaterText.text = m_paramaterName;

        //初期状態を反映させる
        ApplyParameterChange();
    }

    private void Update()
    {
        //入力方向
        Vector2 nav = m_navigateActionRef.action.ReadValue<Vector2>();
        //固定されていないかチェック
        if (!m_isLocked)
        {
            //左キーが押されたら
            if(nav.x < -NAVIGATE_THRESHOLD &&
                 m_previousNav.x >= -NAVIGATE_THRESHOLD)
            {
                //左の行動を入力
                LeftNavAction();
            }
            //右キーが押されたら
            if(nav.x > NAVIGATE_THRESHOLD &&
                 m_previousNav.x <= NAVIGATE_THRESHOLD)
            {
                RightNavAction();
            }

        }

        // 今フリームの値を保存し、次のフレームと比較する
        m_previousNav = nav;
        
    }

    public void OnCursor()
    {
        m_isLocked = false;
    }

    public void OnCursorExit()
    {
        m_isLocked = true;
    }

    public void LeftNavAction()
    {
        // 値を減少させる
        m_defaultValue--;

        // 値が0未満になった場合
        if (m_defaultValue < 0)
        {
            // 最後尾に戻す
            m_defaultValue = m_selectName.Length - 1;
        }

        // 一瞬だけ画像を入れ替える
        FlashArrow(
            m_leftArrowImage, 
            m_defaultLeftArrow, 
            m_OnClickLeftArrow, 
            ref m_leftArrowRoutine
        );

        // 変更を反映
        ApplyParameterChange();
    }

    public void RightNavAction()
    {
        // 値を増加させる
        m_defaultValue++;

        // 値が配列の長さを超過した場合
        if (m_defaultValue >= m_selectName.Length)
        {
            // 最初に戻す
            m_defaultValue = 0;
        }

        // 一瞬だけ画像を入れ替える
        FlashArrow(
            m_rightArrowImage, 
            m_defaultRightArrow, 
            m_OnClickRightArrow, 
            ref m_rightArrowRoutine
        );

        // 変更を反映
        ApplyParameterChange();
    }

    // 矢印を一瞬だけクリック画像にして、通常画像へ戻す
    private void FlashArrow(Image image, Sprite normal, Sprite pressed, ref Coroutine routine)
    {
        if (image == null || !isActiveAndEnabled)
        {
            return;
        }

        // 連打時は前回の戻し待ちを止めて、押し直しとして扱う
        if (routine != null)
        {
            StopCoroutine(routine);
        }

        routine = StartCoroutine(FlashArrowRoutine(image, normal, pressed));
    }

    private System.Collections.IEnumerator FlashArrowRoutine(Image image, Sprite normal, Sprite pressed)
    {
        image.sprite = pressed;
        yield return new WaitForSecondsRealtime(m_arrowPressDuration);
        image.sprite = normal;
    }

    // ----------------------------------------------------
    //  外部（セーブデータ）から初期値をUIにセットするメソッド
    // ----------------------------------------------------
    public void SetDefaultIndex(int index)
    {
        // 範囲外のエラーを防ぐため、0 ～ 配列の最大値 の間に収める
        m_defaultValue = Mathf.Clamp(index, 0, m_selectName.Length - 1);

        // テキストを更新
        m_selectText.text = m_selectName[m_defaultValue];
    }

    // ----------------------------------------------------
    //  文字列だけでなく「数値(インデックス)」も通知するように変更
    // ----------------------------------------------------
    private void ApplyParameterChange()
    {
        m_selectText.text = m_selectName[m_defaultValue];

        // UI表示用などの通知 (文字列)
        if (m_handleParameterChange != null && m_handleParameterChange.GetPersistentEventCount() > 0)
        {
            m_handleParameterChange.Invoke(m_selectName[m_defaultValue]);
        }

        // SaveDataに渡すための通知 (数値)
        if (m_handleIndexChange != null && m_handleIndexChange.GetPersistentEventCount() > 0)
        {
            m_handleIndexChange.Invoke(m_defaultValue);
        }
    }
}

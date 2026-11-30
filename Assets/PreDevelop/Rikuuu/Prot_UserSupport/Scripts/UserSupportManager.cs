using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class UserSupportManager : MonoBehaviour
{
    // ページの選択状況
    enum ChoseState
    { 
        NONE = 0,   // なし

        MANUAL,     // チュートリアル
        OPTION      // 設定
    }
    // 開いているページ
    ChoseState m_choseState = ChoseState.NONE;

    [Header("ヘッダー関連")]
    // マニュアルボタン
    [SerializeField]
    private SelectButton m_manualButton;
    // オプションボタン
    [SerializeField]
    private SelectButton m_optionButton;


    [Space(20)]
    [Header("メイン関連")]
    [Header("コンテナコントローラ")]
    [SerializeField]
    private ContainerController m_containerController;


    [Space(20)]
    [Header("左コンテナ画像")]
    // 通常時左コンテナテクスチャ（マニュアル）
    [SerializeField]
    private Sprite m_defaultContainerLManualTexture;
    // 選択時左コンテナテクスチャ（マニュアル）
    [SerializeField]
    private Sprite m_OnCursorContainerLManualTexture;

    // 通常時左コンテナテクスチャ（オプション）
    [SerializeField]
    private Sprite m_defaultContainerLOptionTexture;
    // 選択時左コンテナテクスチャ（オプション）
    [SerializeField]
    private Sprite m_OnCursorContainerLOptionTexture;

    [Header("右コンテナ画像")]
    // 通常時右コンテナテクスチャ（マニュアル）
    [SerializeField]
    private Sprite m_defaultContainerRManualTexture;
    // 選択時右コンテナテクスチャ（マニュアル）
    [SerializeField]
    private Sprite m_OnCursorContainerRManualTexture;
    // 通常時右コンテナテクスチャ（オプション）
    [SerializeField]
    private Sprite m_defaultContainerROptionTexture;
    // 選択時右コンテナテクスチャ（オプション）
    [SerializeField]
    private Sprite m_OnCursorContainerROptionTexture;


    [Space(20)]
    [Header("マニュアル関連")]
    [SerializeField]
    private GameObject[] m_manualItems;

    [Header("オプション関連")]
    [SerializeField]
    private GameObject[] m_optionItems;

    [Header("ページ切り替え時に呼ぶ処理")]
    [SerializeField]
    private UnityEvent m_onChangePageEvent;

    [Header("入力判定関連")]
    // ページ切り替えキーが押される判定
    [SerializeField]
    private InputActionReference m_changePageLeftActionRef;
    [SerializeField]
    private InputActionReference m_changePageRightActionRef;

    private void OnEnable()
    {
        m_changePageLeftActionRef?.action.Enable();
        m_changePageRightActionRef?.action.Enable();

        if (m_changePageLeftActionRef == null)
        {
            Debug.LogWarning($"{gameObject.name}: {m_changePageLeftActionRef} が設定されていません。Inspectorで割り当ててください。", this);
            return;
        }
        if (m_changePageRightActionRef == null)
        {
            Debug.LogWarning($"{gameObject.name}: {m_changePageRightActionRef} が設定されていません。Inspectorで割り当ててください。", this);
            return;
        }
    }

    private void OnDisable()
    {
    }

    public void Initialize(MenuOpenTargetType openTargetType)
    {
        ChangePage(openTargetType);
    }

    private void Start()
    {
        // 指定されたページを開く(指定がなければオプション)
        ChangePage(UserSupportOpenRequest.Consume());
    }

    private void Update()
    {
        // ページの切り替え
        if(WasPressedChangeKey())
        {
            Debug.LogWarning($"[Page] key pressed. listeners={m_onChangePageEvent.GetPersistentEventCount()}");

            // 関数を呼び出す
            m_onChangePageEvent?.Invoke();

            if(m_choseState != ChoseState.MANUAL)
            {
                // マニュアルページにする
                m_choseState = ChoseState.MANUAL;

                // 切り替え関数を実行する
                ChangeToManualPage();
            }
            else if (m_choseState != ChoseState.OPTION)
            {
                // オプションページにする
                m_choseState = ChoseState.OPTION;

                // 切り替え関数を実行する
                ChangeToOptionPage();
            }
        }
    }

    void ChangePage(MenuOpenTargetType openTargetType)
    {
        switch (openTargetType)
        {
            case MenuOpenTargetType.MANUAL:
                if (m_choseState == ChoseState.MANUAL) 
                { 
                    break; 
                }
                
                // マニュアルページにする
                m_choseState = ChoseState.MANUAL;
                // 切り替え関数を実行する
                ChangeToManualPage();
                break;

            case MenuOpenTargetType.OPTIONS:
                if (m_choseState == ChoseState.OPTION) 
                { 
                    break; 
                }

                // オプションページにする
                m_choseState = ChoseState.OPTION;
                // 切り替え関数を実行する
                ChangeToOptionPage();
                break;
        }
    }

    // 切り替え ----------------------------------------------

    // マニュアルページへの切り替え
    void ChangeToManualPage()
    {
        // アイテムの表示切替
        foreach (var item in m_optionItems)
        {
            item.SetActive(false);
        }
        foreach (var item in m_manualItems)
        {
            item.SetActive(true);
        }

        // マニュアルテクスチャを表示する
        m_manualButton.OnCursor();
        // オプションテクスチャを薄くする
        m_optionButton.OnCursorExit();

        // テクスチャを入れ替える
        ChangeTexture(ChoseState.MANUAL);

        // 選択しているコンテナを左にする
        m_containerController.ChangeToLeft();
    }

    // オプションページへの切り替え
    void ChangeToOptionPage()
    {
        // アイテムの表示切替
        foreach (var item in m_manualItems)
        {
            item.SetActive(false);
        }
        foreach (var item in m_optionItems)
        {
            item.SetActive(true);
        }

        // オプションテクスチャを表示する
        m_optionButton.OnCursor();
        // マニュアルテクスチャを薄くする
        m_manualButton.OnCursorExit();

        // テクスチャを入れ替える
        ChangeTexture(ChoseState.OPTION);

        // 選択しているコンテナを左にする
        m_containerController.ChangeToLeft();
    }

    // ------------------------------------------------------

    private void ChangeTexture(ChoseState choice)
    {
        switch (choice)
        {
            case ChoseState.MANUAL:
                m_containerController.SetContainerTexture(
                    m_defaultContainerLManualTexture,
                    m_OnCursorContainerLManualTexture,
                    m_defaultContainerRManualTexture,
                    m_OnCursorContainerRManualTexture
                );
                break;

            case ChoseState.OPTION:
                m_containerController.SetContainerTexture(
                    m_defaultContainerLOptionTexture,
                    m_OnCursorContainerLOptionTexture,
                    m_defaultContainerROptionTexture,
                    m_OnCursorContainerROptionTexture
                );
                break;

            default:
                break;
        }
    }

    private bool WasPressedChangeKey()
    {
        return ((m_changePageLeftActionRef != null && m_changePageLeftActionRef.action.WasPressedThisFrame()) ||
                (m_changePageRightActionRef != null && m_changePageRightActionRef.action.WasPressedThisFrame()));
    }
}

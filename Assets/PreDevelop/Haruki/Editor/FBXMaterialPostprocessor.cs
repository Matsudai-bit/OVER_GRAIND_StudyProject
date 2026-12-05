using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;

/// <summary>
/// FBX の初回インポートを検知し、マテリアル分離処理をスケジュールするポストプロセッサです。
/// </summary>
public class FBXMaterialPostprocessor : AssetPostprocessor
{
    /// <summary>対象とする FBX ファイルの拡張子。</summary>
    private const string FBX_EXTENSION = ".fbx";

    /// <summary>初回インポートと判定された FBX パスの一覧。</summary>
    private static readonly HashSet<string> m_newlyImportedFbxPaths = new HashSet<string>();

    /// <summary>マテリアル分離確認待ちの FBX パス一覧。</summary>
    private static readonly List<string> m_pendingFbxPaths = new List<string>();

    /// <summary>遅延実行がスケジュール済みかどうか。</summary>
    private static bool m_isProcessingScheduled = false;

    /// <summary>
    /// モデルインポート開始時に、初回インポートの FBX を検知してマテリアル読み込み設定を行います。
    /// </summary>
    private void OnPreprocessModel()
    {
        // FBX ファイル以外は対象外とする
        if (!IsFbxAsset(assetPath))
        {
            return;
        }

        ModelImporter importer = assetImporter as ModelImporter;
        if (importer == null)
        {
            return;
        }

        // 既に .meta ファイルが存在する再インポートの場合は対象外とする
        if (!importer.importSettingsMissing)
        {
            return;
        }

        // Unity 6 のデフォルト設定等でマテリアルが無効な場合、読み込みを有効化する
        if (importer.materialImportMode == ModelImporterMaterialImportMode.None)
        {
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        }

        // 初回インポート対象の FBX として記録する
        m_newlyImportedFbxPaths.Add(assetPath);
    }

    /// <summary>
    /// 全アセットのインポート完了後、初回インポート対象の FBX を処理待ちリストへ登録します。
    /// </summary>
    /// <param name="importedAssets">インポートされたアセットのパス一覧。</param>
    /// <param name="deletedAssets">削除されたアセットのパス一覧。</param>
    /// <param name="movedAssets">移動後のアセットのパス一覧。</param>
    /// <param name="movedFromAssetPaths">移動前のアセットのパス一覧。</param>
    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (importedAssets == null || importedAssets.Length == 0)
        {
            return;
        }

        bool hasNewTarget = false;

        // 初回インポートとして記録された FBX のみを処理待ちリストへ移す
        foreach (string assetPath in importedAssets)
        {
            if (m_newlyImportedFbxPaths.Remove(assetPath))
            {
                if (!m_pendingFbxPaths.Contains(assetPath))
                {
                    m_pendingFbxPaths.Add(assetPath);
                    hasNewTarget = true;
                }
            }
        }

        // 新たな対象がある場合のみ遅延実行を予約する
        if (hasNewTarget)
        {
            ScheduleMaterialExtraction();
        }
    }

    /// <summary>
    /// インポート処理完了後の安全なタイミングで分離処理が実行されるよう予約します。
    /// </summary>
    private static void ScheduleMaterialExtraction()
    {
        if (m_isProcessingScheduled)
        {
            return;
        }

        m_isProcessingScheduled = true;
        EditorApplication.delayCall += ProcessPendingFbxAssets;
    }

    /// <summary>
    /// 処理待ちの初回インポート FBX に対して確認とマテリアル分離を実行します。
    /// </summary>
    private static void ProcessPendingFbxAssets()
    {
        m_isProcessingScheduled = false;

        if (m_pendingFbxPaths.Count == 0)
        {
            return;
        }

        // 再インポートによるリスト変更を防ぐため、処理対象をコピーしてクリアする
        List<string> targetPaths = new List<string>(m_pendingFbxPaths);
        m_pendingFbxPaths.Clear();

        foreach (string assetPath in targetPaths)
        {
            FBXMaterialExtractor.TryExtractMaterialsWithConfirmation(assetPath);
        }
    }

    /// <summary>
    /// 指定されたパスが FBX ファイルかどうかを判定します。
    /// </summary>
    /// <param name="assetPath">判定対象のアセットパス。</param>
    /// <returns>
    /// true：FBX ファイルです。
    /// false：FBX ファイルではありません。
    /// </returns>
    private static bool IsFbxAsset(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
        {
            return false;
        }

        string extension = Path.GetExtension(assetPath);
        return string.Equals(extension, FBX_EXTENSION, StringComparison.OrdinalIgnoreCase);
    }
}
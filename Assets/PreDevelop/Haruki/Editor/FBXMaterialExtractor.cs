using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// FBX 内のマテリアルを外部アセットとして分離・リマップする機能を提供します。
/// </summary>
public static class FBXMaterialExtractor
{
    /// <summary>新規マテリアル作成時に適用する Shader Graph のパス。</summary>
    private const string SHADER_PATH = "Assets/PreDevelop/Haruki/ShaderGraph/SG_main.shadergraph";

    /// <summary>マテリアルアセットの拡張子。</summary>
    private const string MATERIAL_EXTENSION = ".mat";

    /// <summary>フォールバック用の標準シェーダー名。</summary>
    private const string FALLBACK_SHADER_NAME = "Standard";

    /// <summary>確認ダイアログのタイトル。</summary>
    private const string DIALOG_TITLE = "FBX マテリアル分離の確認";

    /// <summary>確認ダイアログの実行ボタンラベル。</summary>
    private const string DIALOG_OK_LABEL = "分離する";

    /// <summary>確認ダイアログのキャンセルボタンラベル。</summary>
    private const string DIALOG_CANCEL_LABEL = "分離しない";

    /// <summary>
    /// ユーザーに確認ウィンドウを表示し、承認された場合のみマテリアルを分離・リマップします。
    /// </summary>
    /// <param name="assetPath">対象の FBX アセットパス。</param>
    /// <returns>
    /// true：マテリアルの分離と再インポートを実行しました。
    /// false：キャンセルされたか、処理対象のマテリアルが存在しませんでした。
    /// </returns>
    public static bool TryExtractMaterialsWithConfirmation(string assetPath)
    {
        // バッチモード実行時はダイアログ表示による停止を防ぐため中断する
        if (Application.isBatchMode)
        {
            return false;
        }

        if (string.IsNullOrEmpty(assetPath))
        {
            return false;
        }

        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
        {
            return false;
        }

        // 未リマップのマテリアル名一覧を取得し、対象がなければダイアログを出さない
        List<string> unremappedMaterialNames = GetUnremappedMaterialNames(assetPath, importer);
        if (unremappedMaterialNames.Count == 0)
        {
            return false;
        }

        // ユーザーに分離を行うかどうかを確認する
        if (!ConfirmMaterialExtraction(assetPath, unremappedMaterialNames.Count))
        {
            return false;
        }

        return ExtractAndRemapMaterials(assetPath, importer, unremappedMaterialNames);
    }

    /// <summary>
    /// FBX 内に含まれる未リマップのマテリアル名一覧を取得します。
    /// </summary>
    /// <param name="assetPath">対象の FBX アセットパス。</param>
    /// <param name="importer">対象の ModelImporter。</param>
    /// <returns>未リマップのマテリアル名一覧。</returns>
    private static List<string> GetUnremappedMaterialNames(string assetPath, ModelImporter importer)
    {
        List<string> materialNames = new List<string>();
        Dictionary<AssetImporter.SourceAssetIdentifier, Object> externalMap = importer.GetExternalObjectMap();
        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);

        foreach (Object subAsset in subAssets)
        {
            if (!(subAsset is Material fbxMaterial))
            {
                continue;
            }

            string materialName = fbxMaterial.name;
            if (string.IsNullOrEmpty(materialName))
            {
                continue;
            }

            // 既に外部マテリアルへリマップ済みの場合はスキップする
            if (IsAlreadyRemapped(externalMap, materialName))
            {
                continue;
            }

            if (!materialNames.Contains(materialName))
            {
                materialNames.Add(materialName);
            }
        }

        return materialNames;
    }

    /// <summary>
    /// 指定したマテリアル名が既に外部マテリアルへリマップ済みかどうかを判定します。
    /// </summary>
    /// <param name="externalMap">現在の外部オブジェクトマップ。</param>
    /// <param name="materialName">確認対象のマテリアル名。</param>
    /// <returns>
    /// true：既に外部マテリアルがリマップされています。
    /// false：まだリマップされていません。
    /// </returns>
    private static bool IsAlreadyRemapped(
        Dictionary<AssetImporter.SourceAssetIdentifier, Object> externalMap,
        string materialName)
    {
        AssetImporter.SourceAssetIdentifier sourceId =
            new AssetImporter.SourceAssetIdentifier(typeof(Material), materialName);

        return externalMap.TryGetValue(sourceId, out Object mappedObject) && mappedObject != null;
    }

    /// <summary>
    /// マテリアル分離を行うかどうかの確認ウィンドウを表示します。
    /// </summary>
    /// <param name="assetPath">対象の FBX アセットパス。</param>
    /// <param name="materialCount">分離対象のマテリアル数。</param>
    /// <returns>
    /// true：ユーザーが分離するを選択しました。
    /// false：ユーザーが分離しないを選択しました。
    /// </returns>
    private static bool ConfirmMaterialExtraction(string assetPath, int materialCount)
    {
        string fileName = Path.GetFileName(assetPath);
        string message = $"{fileName} には未分離のマテリアルが {materialCount} 件含まれています。\n" +
                         "マテリアルを外部アセットとして分離・リマップしますか？";

        return EditorUtility.DisplayDialog(
            DIALOG_TITLE,
            message,
            DIALOG_OK_LABEL,
            DIALOG_CANCEL_LABEL);
    }

    /// <summary>
    /// 対象マテリアルを検索または新規作成し、FBX へリマップして再インポートします。
    /// </summary>
    /// <param name="assetPath">対象の FBX アセットパス。</param>
    /// <param name="importer">対象の ModelImporter。</param>
    /// <param name="materialNames">分離対象のマテリアル名一覧。</param>
    /// <returns>
    /// true：1件以上のマテリアルをリマップして再インポートしました。
    /// false：リマップが行われませんでした。
    /// </returns>
    private static bool ExtractAndRemapMaterials(
        string assetPath,
        ModelImporter importer,
        List<string> materialNames)
    {
        string fbxDirectory = Path.GetDirectoryName(assetPath);
        if (string.IsNullOrEmpty(fbxDirectory))
        {
            return false;
        }

        bool needsReimport = false;

        // 各マテリアルに対して既存検索または新規作成を行い、リマップを登録する
        foreach (string materialName in materialNames)
        {
            Material targetMaterial = FindOrCreateMaterial(materialName, fbxDirectory);
            if (targetMaterial == null)
            {
                continue;
            }

            AssetImporter.SourceAssetIdentifier sourceId =
                new AssetImporter.SourceAssetIdentifier(typeof(Material), materialName);

            importer.AddRemap(sourceId, targetMaterial);
            needsReimport = true;
        }

        // 新たなリマップが設定された場合のみ保存して再インポートする
        if (needsReimport)
        {
            importer.SaveAndReimport();
        }

        return needsReimport;
    }

    /// <summary>
    /// 同名マテリアルを検索し、見つからない場合は新規作成して返します。
    /// </summary>
    /// <param name="materialName">対象のマテリアル名。</param>
    /// <param name="fbxDirectory">FBX が配置されているディレクトリパス。</param>
    /// <returns>取得または作成したマテリアル。</returns>
    private static Material FindOrCreateMaterial(string materialName, string fbxDirectory)
    {
        // 判定1：FBX と同じ階層に同名のマテリアルがあるか検索する
        string expectedMaterialPath =
            Path.Combine(fbxDirectory, $"{materialName}{MATERIAL_EXTENSION}").Replace("\\", "/");
        Material targetMaterial = AssetDatabase.LoadAssetAtPath<Material>(expectedMaterialPath);

        if (targetMaterial != null)
        {
            return targetMaterial;
        }

        // 判定2：プロジェクト内の他の場所に同名のマテリアルがあるか検索する
        targetMaterial = FindMaterialInProject(materialName);
        if (targetMaterial != null)
        {
            return targetMaterial;
        }

        // 判定3：どこにもなければ指定シェーダーで新規マテリアルを作成する
        return CreateCustomMaterial(materialName, expectedMaterialPath);
    }

    /// <summary>
    /// プロジェクト全体から完全一致する名前のマテリアルを検索します。
    /// </summary>
    /// <param name="materialName">検索するマテリアル名。</param>
    /// <returns>見つかったマテリアル。存在しない場合は null。</returns>
    private static Material FindMaterialInProject(string materialName)
    {
        string[] guids = AssetDatabase.FindAssets($"t:Material {materialName}");

        foreach (string guid in guids)
        {
            string foundPath = AssetDatabase.GUIDToAssetPath(guid);
            string foundName = Path.GetFileNameWithoutExtension(foundPath);

            if (string.Equals(foundName, materialName, StringComparison.Ordinal))
            {
                return AssetDatabase.LoadAssetAtPath<Material>(foundPath);
            }
        }

        return null;
    }

    /// <summary>
    /// 指定パスにカスタムシェーダーを適用した新規マテリアルを作成します。
    /// </summary>
    /// <param name="materialName">作成するマテリアル名。</param>
    /// <param name="savePath">保存先のアセットパス。</param>
    /// <returns>作成されたマテリアル。シェーダーが見つからない場合は null。</returns>
    private static Material CreateCustomMaterial(string materialName, string savePath)
    {
        Shader targetShader = GetDefaultShader();
        if (targetShader == null)
        {
            Debug.LogWarning($"マテリアル '{materialName}' に適用できるシェーダーが見つかりませんでした。");
            return null;
        }

        Material createdMaterial = new Material(targetShader)
        {
            name = materialName
        };

        AssetDatabase.CreateAsset(createdMaterial, savePath);
        return createdMaterial;
    }

    /// <summary>
    /// 新規マテリアル作成時に適用するシェーダーを取得します。
    /// </summary>
    /// <returns>適用対象のシェーダー。</returns>
    private static Shader GetDefaultShader()
    {
        // 指定された Shader Graph を最優先で読み込む
        Shader customShader = AssetDatabase.LoadAssetAtPath<Shader>(SHADER_PATH);
        if (customShader != null)
        {
            return customShader;
        }

        // 見つからない場合は現在のレンダーパイプラインのデフォルトシェーダーを使用する
        RenderPipelineAsset pipelineAsset = GraphicsSettings.currentRenderPipeline;
        if (pipelineAsset != null &&
            pipelineAsset.defaultMaterial != null &&
            pipelineAsset.defaultMaterial.shader != null)
        {
            return pipelineAsset.defaultMaterial.shader;
        }

        // 最終フォールバックとしてビルトインの Standard シェーダーを返す
        return Shader.Find(FALLBACK_SHADER_NAME);
    }
}
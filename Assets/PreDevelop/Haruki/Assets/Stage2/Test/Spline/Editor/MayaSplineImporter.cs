using System;
using System.Collections.Generic;
using System.IO;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Splines;

public class MayaSplineImporter
{
    [Serializable]
    private class SplineFileData
    {
        public List<SplineData> splines;
    }

    [Serializable]
    private class SplineData
    {
        public string name;
        public bool closed;
        public List<KnotData> knots;
    }

    [Serializable]
    private class KnotData
    {
        public float[] position;
        public float[] tangentIn;
        public float[] tangentOut;
    }

    [MenuItem("Tools/Haruki/Import Maya Spline JSON")]
    public static void ImportJson()
    {
        string path = EditorUtility.OpenFilePanel("Select Maya Spline JSON", "", "json");
        if (string.IsNullOrEmpty(path)) return;

        string json = File.ReadAllText(path);
        SplineFileData data = JsonUtility.FromJson<SplineFileData>(json);

        if (data == null || data.splines == null || data.splines.Count == 0)
        {
            Debug.LogWarning("有効なスプラインデータが見つかりませんでした。");
            return;
        }

        foreach (var sData in data.splines)
        {
            GameObject go = new GameObject(string.IsNullOrEmpty(sData.name) ? "MayaSpline" : sData.name);
            Undo.RegisterCreatedObjectUndo(go, "Import Maya Spline");

            SplineContainer container = go.AddComponent<SplineContainer>();
            Spline spline = container.Spline;
            spline.Clear();
            spline.Closed = sData.closed;

            foreach (var k in sData.knots)
            {
                float3 pos = new float3(k.position[0], k.position[1], k.position[2]);
                float3 tIn = new float3(k.tangentIn[0], k.tangentIn[1], k.tangentIn[2]);
                float3 tOut = new float3(k.tangentOut[0], k.tangentOut[1], k.tangentOut[2]);

                // 回転はIdentityにし、Mayaのハンドル形状をそのまま再現するためTangentMode.Brokenを指定
                BezierKnot knot = new BezierKnot(pos, tIn, tOut, quaternion.identity);
                spline.Add(knot, TangentMode.Broken);
            }
        }

        Debug.Log($"Imported {data.splines.Count} spline(s) from Maya.");
    }
}
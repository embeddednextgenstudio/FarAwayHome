using System;
using System.IO;
using System.Text;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Unity.InferenceEngine;
internal static class ApartmentNeuralProbe
{
    [MenuItem("Tools/Far Away Home/Experiments/Run Apartment Mosaic Probe")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("Edit Mode required."); return; }
        // The released Mosaic ONNX graph has a fixed 224-by-224 input.
        const int size = 224, count = 48, plane = size * size;

        var asset = AssetDatabase.LoadAssetAtPath<ModelAsset>("Assets/FPS/Scripts/Gameplay/Editor/ApartmentNeuralProbe/mosaic-9.onnx");
        if (!asset) { Debug.LogError("Mosaic model failed to import."); return; }
        using var worker = new Worker(ModelLoader.Load(asset), BackendType.GPUCompute);
        var input = new float[plane * 3];
        var source = Resources.Load<GameObject>("WorldAdditions/cyberpunk-apartment");
        var scene = EditorSceneManager.NewPreviewScene();
        var rt = new RenderTexture(size, size, 24);
        var frame = new Texture2D(size, size, TextureFormat.RGB24, false);
        var sheet = new Texture2D(size * 4, size, TextureFormat.RGB24, false);
        var old = RenderTexture.active;
        var values = new double[count];
        var modelValues = new double[count];
        var combined = new double[count];
        Color32[] staticImage = null;
        int staticMismatch = 0;
        var csv = new StringBuilder("frame,x,y,z,yaw_deg,urp_render_and_readback_ms,model_roundtrip_ms,combined_ms\n");
        try
        {
            var room = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
            room.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var view = new GameObject("Apartment baseline camera").AddComponent<Camera>();
            SceneManager.MoveGameObjectToScene(view.gameObject, scene);
            view.scene = scene;
            view.enabled = false;
            view.aspect = 1f;
            view.fieldOfView = 58f;
            view.nearClipPlane = .06f;
            view.farClipPlane = 35f;
            view.useOcclusionCulling = false;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.035f, .05f, .08f);
            var light = new GameObject("Apartment test key light").AddComponent<Light>();
            SceneManager.MoveGameObjectToScene(light.gameObject, scene);
            light.type = LightType.Point;
            light.transform.position = new Vector3(-.6f, 2.55f, .4f);
            light.range = 9f;
            light.intensity = 4f;
            rt.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            for (int i = -8; i < count; i++)
            {
                float t = Mathf.Clamp01(i / (float)(count - 1));
                var position = Vector3.Lerp(new Vector3(-2.2f, 2.03f, -2.3f), new Vector3(-.8f, 2.03f, -.75f), t);
                var target = Vector3.Lerp(new Vector3(.9f, 1.65f, .6f), new Vector3(1.45f, 1.45f, 2.4f), t);
                view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
                double start = EditorApplication.timeSinceStartup;
                RenderPipeline.SubmitRenderRequest(view, request);
                RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                double elapsed = (EditorApplication.timeSinceStartup - start) * 1000;
                double modelStart = EditorApplication.timeSinceStartup;
                Color32[] rgb = frame.GetPixels32();
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Color32 c = rgb[(size - 1 - y) * size + x];
                    int pixel = y * size + x;
                    input[pixel] = c.r;
                    input[pixel + plane] = c.g;
                    input[pixel + 2 * plane] = c.b;
                }
                using var tensor = new Tensor<float>(new TensorShape(1, 3, size, size), input);
                worker.Schedule(tensor);
                var output = worker.PeekOutput() as Tensor<float>;
                if (output == null) throw new InvalidOperationException("Expected a float tensor.");
                using var readback = output.ReadbackAndClone();
                var data = readback.DownloadToArray();
                if (data.Length != input.Length) throw new InvalidOperationException("Unexpected Mosaic output dimensions.");
                var styled = new Color32[plane];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int pixel = y * size + x;
                    styled[(size - 1 - y) * size + x] = new Color32(Byte(data[pixel]), Byte(data[pixel + plane]), Byte(data[pixel + plane * 2]), 255);
                }
                double modelMs = (EditorApplication.timeSinceStartup - modelStart) * 1000;
                if (i == -1) staticImage = styled;
                if (i < 0) continue;
                if (i == 0)
                    for (int j = 0; j < plane; j++) if (!styled[j].Equals(staticImage[j])) staticMismatch++;
                modelValues[i] = modelMs;
                combined[i] = modelMs + elapsed;
                values[i] = elapsed;
                csv.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:F4},{2:F4},{3:F4},{4:F3},{5:F3},{6:F3},{7:F3}\n",
                    i, position.x, position.y, position.z, view.transform.eulerAngles.y, elapsed, modelMs, combined[i]);
                if (i == 0 || i == count - 1)
                {
                    int pair = i == 0 ? 0 : 2;
                    var destination = sheet.GetPixels32();
                    for (int y = 0; y < size; y++)
                    {
                        Array.Copy(rgb, y * size, destination, y * size * 4 + pair * size, size);
                        Array.Copy(styled, y * size, destination, y * size * 4 + (pair + 1) * size, size);
                    }
                    sheet.SetPixels32(destination);
                }
            }
            Array.Sort(values);
            Array.Sort(modelValues);
            Array.Sort(combined);
            string outputFolder = Path.GetFullPath("Logs");
            File.WriteAllBytes(Path.Combine(outputFolder, "Apartment Mosaic comparison.png"), sheet.EncodeToPNG());
            File.WriteAllText(Path.Combine(outputFolder, "Apartment Mosaic timing.csv"), csv.ToString());
            Debug.Log($"Apartment Mosaic | 224x224 | GPU: {SystemInfo.graphicsDeviceName} | render+readback {Median(values):F2}/{values[45]:F2} ms | " +
                $"model round trip {Median(modelValues):F2}/{modelValues[45]:F2} ms | combined {Median(combined):F2}/{combined[45]:F2} ms " +
                $"(median/p95). Static repeat: {staticMismatch}/{plane} pixels differed.");
        }
        finally
        {
            RenderTexture.active = old;
            EditorSceneManager.ClosePreviewScene(scene);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(frame);
            UnityEngine.Object.DestroyImmediate(sheet);
        }
    }
    static byte Byte(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);
    static double Median(double[] values) => (values[23] + values[24]) * .5;
}
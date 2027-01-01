using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using ZapFlow.Bootstrap;
using ZapFlow.View;

namespace ZapFlow.Editor;

/// <summary>M0 のシーンを作る。手で直さず、ここを直して作り直す。</summary>
public static class SceneBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/Main.unity";
    const string Generated = "Assets/_Project/Generated";
    static TMP_FontAsset font = null!;
    static readonly Color Ink = new(.945f, .941f, .929f), Dim = new(.66f, .663f, .675f);

    [MenuItem("Tools/Zap Flow Visualizer/シーンを作り直す")]
    public static void Build()
    {
        ProjectSetup.Apply();
        FontBaker.Bake();
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontBaker.AssetPath);
        Directory.CreateDirectory(Generated);
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.skybox = null;

        BuildCamera();
        BuildVolume();
        BuildOstrich();
        BuildSculpture();
        BuildUi();
        new GameObject("App").AddComponent<AppLifetimeScope>();

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[ZF] scene built");
    }

    static void BuildCamera()
    {
        var camera = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        camera.transform.SetPositionAndRotation(new(1.55f, .35f, -11), Quaternion.Euler(1.5f, 0, 0));
        camera.fieldOfView = 30;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.allowHDR = true;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var sky = Shape(PrimitiveType.Sphere, "Backdrop", camera.transform, Material("Backdrop", "ZapFlow/Backdrop"));
        sky.transform.localScale = Vector3.one * 200;
    }

    static void BuildVolume()
    {
        var path = $"{Generated}/Look.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.value = .95f; bloom.intensity.value = .7f; bloom.scatter.value = .62f;
        profile.Add<Tonemapping>(true).mode.value = TonemappingMode.ACES;
        foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
        var volume = new GameObject("Look").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    static void BuildOstrich()
    {
        var material = Material("Ostrich", "ZapFlow/Ostrich");
        material.SetTexture("_Mask", OstrichShape.Create($"{Generated}/Ostrich.asset"));
        var bird = Shape(PrimitiveType.Quad, "Ostrich", null, material);
        bird.transform.position = new(-.9f, -.3f, 8);
        bird.transform.localScale = Vector3.one * 9.6f;
    }

    static void BuildSculpture()
    {
        var root = new GameObject("RoutingNodes").transform;
        var metal = Material("Metal", "ZapFlow/Metal");
        var glass = Material("Glass", "ZapFlow/Metal");
        glass.SetFloat("_Clear", 1); glass.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha); glass.SetFloat("_ZWrite", 0); glass.SetColor("_Tint", new(.75f, .8f, .95f));
        glass.renderQueue = (int)RenderQueue.Transparent + 1;
        var core = Material("Core", "ZapFlow/Glow");
        var streak = Material("Streak", "ZapFlow/Glow");
        streak.SetColor("_Color", new(1.16f, .4f, 2.5f)); streak.SetFloat("_Tail", 2.4f); streak.SetFloat("_Head", 0);
        var ring = Torus(.62f, .018f);

        Vector3[] nodes = { new(-1.55f, -.55f, .1f), new(0, .62f, -.2f), new(1.55f, -.4f, .2f) };
        Vector3[] line = { new(-3.3f, -.9f, .2f), nodes[0], nodes[1], nodes[2], new(2.85f, -.15f, .3f) };
        var cores = new Object[nodes.Length];
        for (var i = 0; i < nodes.Length; i++)
        {
            Place(Shape(PrimitiveType.Sphere, "Glass", root, glass), nodes[i], 1.12f);
            var light = Shape(PrimitiveType.Sphere, "Core", root, core);
            Place(light, nodes[i], .2f);
            cores[i] = light.GetComponent<Renderer>();
            for (var k = 0; k < 2; k++)
            {
                var band = new GameObject("Ring", typeof(MeshFilter), typeof(MeshRenderer));
                band.transform.SetParent(root, false);
                band.transform.SetLocalPositionAndRotation(nodes[i], Quaternion.Euler(70 - k * 62, 20 + i * 35 + k * 40, 0));
                band.GetComponent<MeshFilter>().sharedMesh = ring;
                band.GetComponent<MeshRenderer>().sharedMaterial = metal;
            }
        }
        var streaks = new Object[line.Length - 1];
        for (var i = 0; i < streaks.Length; i++)
        {
            var bar = Shape(PrimitiveType.Cylinder, "Streak", root, streak);
            bar.transform.localPosition = (line[i] + line[i + 1]) / 2;
            bar.transform.localRotation = Quaternion.FromToRotation(Vector3.up, line[i + 1] - line[i]);
            bar.transform.localScale = new(.028f, Vector3.Distance(line[i], line[i + 1]) / 2, .028f);
            streaks[i] = bar.GetComponent<Renderer>();
        }
        var view = new SerializedObject(root.gameObject.AddComponent<FlowSculpture>());
        Fill(view.FindProperty("streaks"), streaks);
        Fill(view.FindProperty("cores"), cores);
        view.FindProperty("coreColor").colorValue = new(3.2f, 2.7f, 2.1f);
        view.ApplyModifiedPropertiesWithoutUndo();
    }

    static void BuildUi()
    {
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new(1280, 800);
        scaler.matchWidthOrHeight = .5f;

        var root = (RectTransform)canvas.transform;
        Label(root, "Title", ProjectSetup.Title, 24, Ink, new(0, 1), new(32, -26), new(560, 34));
        var subtitle = Label(root, "Subtitle", "", 15, Dim, new(0, 1), new(32, -62), new(560, 26));
        var caption = Label(root, "Caption", "", 17, Ink, new(0, 0), new(290, 150), new(300, 28), TextAlignmentOptions.Center);
        var frame = Label(root, "Frame", "", 14, Dim, new(0, 0), new(32, 26), new(400, 24));

        var panel = Box(root, "Panel", new(1, 1), new(-28, -28), new(390, 470), new(.14f, .11f, .21f, .82f));
        var heading = Label(panel, "Heading", "", 20, Ink, new(0, 1), new(26, -22), new(340, 30));
        var list = Label(panel, "List", "", 16, Ink, new(0, 1), new(26, -66), new(340, 300));
        list.lineSpacing = 22;
        var copy = Button(panel, "Copy", new(26, 26), 170);
        var language = Button(panel, "Language", new(206, 26), 130);
        var notice = Label(panel, "Notice", "", 14, Dim, new(0, 0), new(26, 76), new(340, 24));

        var view = new SerializedObject(canvas.AddComponent<StartupView>());
        foreach (var (name, value) in new (string, Object)[] { ("subtitle", subtitle), ("heading", heading), ("list", list), ("frame", frame), ("caption", caption), ("notice", notice), ("copy", copy), ("language", language) })
            view.FindProperty(name).objectReferenceValue = value;
        view.ApplyModifiedPropertiesWithoutUndo();
    }

    static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, params System.Type[] parts)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        foreach (var part in parts) rect.gameObject.AddComponent(part);
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static TMP_Text Label(Transform parent, string name, string text, float size, Color color, Vector2 anchor, Vector2 position, Vector2 area, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
    {
        var label = Rect(parent, name, anchor, position, area).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font; label.text = text; label.fontSize = size; label.color = color; label.alignment = align; label.raycastTarget = false;
        return label;
    }

    static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
    {
        var rect = Rect(parent, name, anchor, position, size);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
        image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = .5f; image.color = color;
        return rect;
    }

    static Button Button(Transform parent, string name, Vector2 position, float width)
    {
        var rect = Box(parent, name, Vector2.zero, position, new(width, 40), new(.42f, .28f, .78f, .75f));
        var label = Label(rect, "Text", "", 15, Ink, new(.5f, .5f), Vector2.zero, new(width, 40), TextAlignmentOptions.Center);
        label.alignment = TextAlignmentOptions.Center;
        return rect.gameObject.AddComponent<Button>();
    }

    static GameObject Shape(PrimitiveType type, string name, Transform? parent, Material material)
    {
        var shape = GameObject.CreatePrimitive(type);
        shape.name = name;
        Object.DestroyImmediate(shape.GetComponent<Collider>());
        shape.transform.SetParent(parent, false);
        var renderer = shape.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return shape;
    }

    static void Place(GameObject shape, Vector3 position, float size)
    {
        shape.transform.localPosition = position;
        shape.transform.localScale = Vector3.one * size;
    }

    static void Fill(SerializedProperty list, Object[] values)
    {
        list.arraySize = values.Length;
        for (var i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    static Material Material(string name, string shader)
    {
        var path = $"{Generated}/{name}.mat";
        AssetDatabase.DeleteAsset(path);
        var material = new Material(Shader.Find(shader));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static Mesh Torus(float radius, float thickness)
    {
        const int Long = 96, Short = 12;
        var vertices = new Vector3[(Long + 1) * (Short + 1)];
        var normals = new Vector3[vertices.Length];
        var triangles = new int[Long * Short * 6];
        for (int i = 0, n = 0; i <= Long; i++)
            for (var j = 0; j <= Short; j++, n++)
            {
                float a = i * Mathf.PI * 2 / Long, b = j * Mathf.PI * 2 / Short;
                var outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a));
                normals[n] = outward * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                vertices[n] = outward * radius + normals[n] * thickness;
            }
        for (int i = 0, n = 0; i < Long; i++)
            for (var j = 0; j < Short; j++)
            {
                int a = i * (Short + 1) + j, b = a + Short + 1;
                foreach (var index in new[] { a, a + 1, b, b, a + 1, b + 1 }) triangles[n++] = index;
            }
        var mesh = new Mesh { name = "Ring", vertices = vertices, normals = normals, triangles = triangles };
        mesh.RecalculateBounds();
        var path = $"{Generated}/Ring.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }
}

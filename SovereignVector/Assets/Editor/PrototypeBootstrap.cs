#if UNITY_EDITOR
using System;
using System.IO;
using SovereignVector;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;

public static class PrototypeBootstrap
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string FontPath = "Assets/Resources/Fonts/Manrope.asset";

    public static string Build()
    {
        if (!QaBuild.TmpReady())
            throw new InvalidOperationException("Import TMP essentials before PrototypeBootstrap.Build.");

        ConfigureTextures();
        ConfigureFont();
        ConfigureMaterials();
        ConfigureRuntimeShaders();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cameraObject = new GameObject("MainCamera");
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 11f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.018f, 0.031f, 0.047f, 1f);
        cameraObject.transform.position = new Vector3(0f, 50f, 0f);
        cameraObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        var app = new GameObject("SOVEREIGN_VECTOR");
        app.AddComponent<GameApp>();
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath) ?? "Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        PlayerSettings.productName = "SOVEREIGN VECTOR - EARTH 2026";
        PlayerSettings.companyName = "Sovereign Vector Studio";
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.runInBackground = true;
        AssetDatabase.SaveAssets();
        return "BOOTSTRAP scene=" + ScenePath + " materials=5 font=" + FontPath + " buildScenes=1";
    }

    private static void ConfigureTextures()
    {
        string[] sprites = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Units", "Assets/Resources/Effects" });
        foreach (string guid in sprites)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 256f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 256;
            importer.SaveAndReimport();
        }

        ConfigureWorldTexture("Assets/Resources/World/earth-day.jpg");
        ConfigureWorldTexture("Assets/Resources/World/earth-night.jpg");
        AssetDatabase.Refresh();
    }

    private static void ConfigureWorldTexture(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new FileNotFoundException("World texture importer not found", path);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = true;
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Bilinear;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 4096;
        importer.SaveAndReimport();
    }

    private static void ConfigureFont()
    {
        Directory.CreateDirectory("Assets/Resources/Fonts");
        if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath) != null) return;
        var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Manrope/Manrope.ttf");
        if (source == null) throw new FileNotFoundException("Manrope source font not found");
        TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA,
            2048, 2048, AtlasPopulationMode.Dynamic, true);
        font.name = "Manrope";
        AssetDatabase.CreateAsset(font, FontPath);
        if (font.material != null)
        {
            font.material.name = "Manrope Material";
            AssetDatabase.AddObjectToAsset(font.material, font);
        }
        if (font.atlasTextures != null && font.atlasTextures.Length > 0 && font.atlasTextures[0] != null)
        {
            font.atlasTextures[0].name = "Manrope Atlas";
            AssetDatabase.AddObjectToAsset(font.atlasTextures[0], font);
        }
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();
    }

    private static void ConfigureMaterials()
    {
        Directory.CreateDirectory("Assets/Resources/Materials");
        CreateUnlit("MapBase", false, Color.white);
        CreateUnlit("MapCountry", true, new Color(0.25f, 0.46f, 0.40f, 0.48f));
        CreateUnlit("MapSelection", true, new Color(1f, 0.62f, 0.18f, 0.70f));
        CreateSpriteMaterial("MapBorder");
        CreateSpriteMaterial("EffectsLine");
    }

    private static void ConfigureRuntimeShaders()
    {
        string[] names =
        {
            "SovereignVector/Environment/Current",
            "SovereignVector/Environment/Cloud",
            "SovereignVector/Environment/Storm",
            "SovereignVector/Environment/Line"
        };
        UnityEngine.Object[] settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (settings.Length == 0) throw new InvalidOperationException("GraphicsSettings asset not found.");
        var serialized = new SerializedObject(settings[0]);
        SerializedProperty included = serialized.FindProperty("m_AlwaysIncludedShaders");
        if (included == null) throw new InvalidOperationException("Always Included Shaders property not found.");
        foreach (string name in names)
        {
            Shader shader = Shader.Find(name);
            if (shader == null) throw new FileNotFoundException("Runtime environment shader not found", name);
            bool exists = false;
            for (int i = 0; i < included.arraySize; i++)
                exists |= included.GetArrayElementAtIndex(i).objectReferenceValue == shader;
            if (exists) continue;
            int index = included.arraySize;
            included.InsertArrayElementAtIndex(index);
            included.GetArrayElementAtIndex(index).objectReferenceValue = shader;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    private static void CreateUnlit(string name, bool transparent, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) throw new InvalidOperationException("URP Unlit shader not found.");
        string path = "Assets/Resources/Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_BaseColor", color);
        if (transparent)
        {
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(material);
    }

    private static void CreateSpriteMaterial(string name)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) throw new InvalidOperationException("Sprites/Default shader not found.");
        string path = "Assets/Resources/Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
    }
}
#endif

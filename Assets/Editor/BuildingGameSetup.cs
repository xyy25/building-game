using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// 可重复执行的场景装配工具：不创建游戏逻辑，只生成资源并把引用写到 Main。
/// 菜单：Tools / Building Game / Rebuild Scene Setup。
/// </summary>
public static class BuildingGameSetup
{
    private const string ScenePath = "Assets/Scenes/MainScene.unity";
    private const string MaterialsFolder = "Assets/Materials";
    private const string PrefabsFolder = "Assets/Prefabs";

    private const string BuildingMeshPath = PrefabsFolder + "/Building.prefab";
    private const string OutlinePath = PrefabsFolder + "/CellOutline.prefab";

    [MenuItem("Tools/Building Game/Rebuild Scene Setup")]
    public static void RebuildScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先退出 Play Mode 再重建场景装配。");

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid()) throw new InvalidOperationException("无法打开主场景。");

        Camera camera = Object.FindObjectOfType<Camera>();
        if (camera == null) throw new InvalidOperationException("MainScene 中缺少摄像机。");
        GameObject cameraObject = camera.gameObject;
        cameraObject.transform.SetParent(null, true);

        // 重复执行时，先清理上一次由工具生成的对象；保留 Map、Ground、相机和灯。
        foreach (GameObject existingRoot in scene.GetRootGameObjects())
        {
            if (existingRoot.name == "GameRoot" || existingRoot.name == "Player" || existingRoot.name == "EventSystem")
                Object.DestroyImmediate(existingRoot);
        }

        GameObject mapObject = GameObject.Find("Map");
        if (mapObject == null) throw new InvalidOperationException("MainScene 中缺少 Map。");
        Transform map = mapObject.transform;
        Transform ground = map.Find("Ground");
        if (ground == null) throw new InvalidOperationException("Map 下缺少 Ground。");

        for (int i = map.childCount - 1; i >= 0; i--)
        {
            Transform child = map.GetChild(i);
            if (child == ground) continue;
            if (child.name.StartsWith("Building", StringComparison.Ordinal) ||
                child.name.StartsWith("CellOutline", StringComparison.Ordinal))
                Object.DestroyImmediate(child.gameObject);
        }

        EnsureFolder(MaterialsFolder);
        EnsureFolder(PrefabsFolder);

        Material buildingMaterial = CreateMaterial(MaterialsFolder + "/Building.mat", "Standard",
            new Color(0.93f, 0.55f, 0.23f, 1f), 0.22f);
        Material groundMaterial = CreateMaterial(MaterialsFolder + "/Ground.mat", "Standard",
            new Color(0.205f, 0.275f, 0.325f, 1f), 0.12f);
        Material selectedMaterial = CreateMaterial(MaterialsFolder + "/CellSelectedRed.mat", "Unlit/Color",
            new Color(1f, 0.20f, 0.17f, 1f), 0f);
        Material pendingMaterial = CreateMaterial(MaterialsFolder + "/CellPendingYellow.mat", "Unlit/Color",
            new Color(1f, 0.79f, 0.14f, 1f), 0f);
        Material outlinePlaceholder = CreateMaterial(MaterialsFolder + "/CellOutlinePlaceholder.mat", "Unlit/Color",
            Color.white, 0f);

        MeshRenderer groundRenderer = ground.GetComponent<MeshRenderer>();
        if (groundRenderer == null) throw new InvalidOperationException("Ground 缺少 MeshRenderer。");
        groundRenderer.sharedMaterial = groundMaterial;

        GameObject buildingPrefab = CreateBuildingPrefab(buildingMaterial);
        GameObject outlinePrefab = CreateOutlinePrefab(outlinePlaceholder);

        // 玩家根节点的脚底在 y=0；相机保持为它的子节点，局部位置固定 (0,1,0)。
        GameObject playerObject = new GameObject("Player");
        playerObject.transform.position = new Vector3(0.5f, 0f, 0.5f);
        playerObject.transform.rotation = Quaternion.identity;
        FirstPersonPlayer player = playerObject.AddComponent<FirstPersonPlayer>();

        cameraObject.name = "Main Camera";
        cameraObject.tag = "MainCamera";
        cameraObject.transform.SetParent(playerObject.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 1f, 0f);
        cameraObject.transform.localRotation = Quaternion.identity;
        cameraObject.transform.localScale = Vector3.one;
        camera.nearClipPlane = 0.05f;

        SerializedObject playerSO = new SerializedObject(player);
        SetRequired(playerSO, "viewCamera").objectReferenceValue = camera;
        SetRequired(playerSO, "moveSpeed").floatValue = 3f;
        SetRequired(playerSO, "mouseSensitivity").floatValue = 2.2f;
        SetRequired(playerSO, "minPitch").floatValue = -80f;
        SetRequired(playerSO, "maxPitch").floatValue = 80f;
        playerSO.ApplyModifiedPropertiesWithoutUndo();

        GameObject rootObject = new GameObject("GameRoot");
        rootObject.transform.position = Vector3.zero;
        rootObject.transform.rotation = Quaternion.identity;
        rootObject.transform.localScale = Vector3.one;
        Main main = rootObject.AddComponent<Main>();
        GameHud hud = rootObject.AddComponent<GameHud>();

        SerializedObject mainSO = new SerializedObject(main);
        SerializedProperty configProperty = SetRequired(mainSO, "config");
        SetVector2Int(configProperty, "mapSize", 2, 2);
        SetVector2Int(configProperty, "playerSpawnCell", 0, 0);
        SetRequired(configProperty, "initialCoins").intValue = 180;
        SetRequired(configProperty, "buildCost").intValue = 60;
        SetRequired(configProperty, "demolishRefund").intValue = 30;
        SetRequired(configProperty, "operationRange").floatValue = 3f;

        SetRequired(mainSO, "mapRoot").objectReferenceValue = map;
        SetRequired(mainSO, "ground").objectReferenceValue = ground;
        SetRequired(mainSO, "player").objectReferenceValue = player;
        SetRequired(mainSO, "hud").objectReferenceValue = hud;
        SetRequired(mainSO, "buildingPrefab").objectReferenceValue = buildingPrefab;
        SetRequired(mainSO, "cellOutlinePrefab").objectReferenceValue = outlinePrefab;
        SetRequired(mainSO, "selectedOutlineMaterial").objectReferenceValue = selectedMaterial;
        SetRequired(mainSO, "pendingOutlineMaterial").objectReferenceValue = pendingMaterial;
        mainSO.ApplyModifiedPropertiesWithoutUndo();

        // 旧版 Input Manager 的 UGUI 输入模块。
        GameObject eventSystemObject = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        eventSystemObject.transform.SetParent(null);

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidOperationException("保存 MainScene 失败。");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[BuildingGame] MainScene 装配完成：已创建 Building/CellOutline Prefab、材料、Player、GameRoot 和 HUD 脚本引用。");
    }

    private static GameObject CreateBuildingPrefab(Material material)
    {
        DeleteAssetIfExists(BuildingMeshPath);

        GameObject root = new GameObject("Building");
        GameObject model = GameObject.CreatePrimitive(PrimitiveType.Cube);
        model.name = "Model";
        Object.DestroyImmediate(model.GetComponent<Collider>());
        model.transform.SetParent(root.transform, false);
        model.transform.localPosition = new Vector3(0f, 0.5f, 0f); // Pivot 在底面中心
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        MeshRenderer renderer = model.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        renderer.receiveShadows = true;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BuildingMeshPath);
        Object.DestroyImmediate(root);
        if (prefab == null) throw new InvalidOperationException("创建 Building.prefab 失败。");
        return prefab;
    }

    private static GameObject CreateOutlinePrefab(Material placeholder)
    {
        DeleteAssetIfExists(OutlinePath);

        Vector3[] corners =
        {
            new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
            new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f),
            new Vector3(-0.5f, 1f, -0.5f), new Vector3(0.5f, 1f, -0.5f),
            new Vector3(0.5f, 1f, 0.5f), new Vector3(-0.5f, 1f, 0.5f)
        };

        int[,] edges =
        {
            {0, 1}, {1, 2}, {2, 3}, {3, 0},
            {4, 5}, {5, 6}, {6, 7}, {7, 4},
            {0, 4}, {1, 5}, {2, 6}, {3, 7}
        };

        GameObject root = new GameObject("CellOutline");
        root.AddComponent<CellOutlineView>();

        for (int i = 0; i < edges.GetLength(0); i++)
        {
            GameObject edgeObject = new GameObject("Edge_" + i.ToString("00"));
            edgeObject.transform.SetParent(root.transform, false);

            LineRenderer line = edgeObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = false;
            line.positionCount = 2;
            line.SetPosition(0, corners[edges[i, 0]]);
            line.SetPosition(1, corners[edges[i, 1]]);
            line.startWidth = 0.018f;
            line.endWidth = 0.018f;
            line.startColor = Color.white;
            line.endColor = Color.white;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.numCapVertices = 0;
            line.numCornerVertices = 0;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.generateLightingData = false;
            line.sharedMaterial = placeholder;
        }

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, OutlinePath);
        Object.DestroyImmediate(root);
        if (prefab == null) throw new InvalidOperationException("创建 CellOutline.prefab 失败。");
        return prefab;
    }

    private static Material CreateMaterial(string assetPath, string shaderName, Color color, float glossiness)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null) throw new InvalidOperationException("找不到 Shader：" + shaderName);

        DeleteAssetIfExists(assetPath);
        Material material = new Material(shader);
        material.color = color;
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", glossiness);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        AssetDatabase.CreateAsset(material, assetPath);
        return material;
    }

    private static void DeleteAssetIfExists(string assetPath)
    {
        if (AssetDatabase.LoadAssetAtPath<Object>(assetPath) != null)
            AssetDatabase.DeleteAsset(assetPath);
        else if (File.Exists(assetPath))
            File.Delete(assetPath);
    }

    private static void EnsureFolder(string folder)
    {
        string[] parts = folder.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private static SerializedProperty SetRequired(SerializedObject serializedObject, string name)
    {
        SerializedProperty property = serializedObject.FindProperty(name);
        if (property == null)
            throw new InvalidOperationException("找不到序列化字段：" + serializedObject.targetObject.GetType().Name + "." + name);
        return property;
    }

    private static SerializedProperty SetRequired(SerializedProperty parent, string name)
    {
        SerializedProperty property = parent.FindPropertyRelative(name);
        if (property == null)
            throw new InvalidOperationException("找不到嵌套序列化字段：" + parent.name + "." + name);
        return property;
    }

    private static void SetVector2Int(SerializedProperty parent, string name, int x, int y)
    {
        SerializedProperty property = SetRequired(parent, name);
        SetRequired(property, "x").intValue = x;
        SetRequired(property, "y").intValue = y;
    }
}

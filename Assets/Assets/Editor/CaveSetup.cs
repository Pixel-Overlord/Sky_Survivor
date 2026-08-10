using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/*
 * One click wiring for the endless cave.
 *
 * Creates the Cave object, points it at the player, hooks up the materials, puts
 * the camera on CameraFollow and clears out what is left of the random building
 * spawner. Everything it touches is a normal scene edit, undoable with Ctrl+Z.
 */
public static class CaveSetup
{
    private const string RockMaterialPath = "Assets/Assets/Material/CaveRock.mat";
    private const string RockShaderName = "Sky Survivor/Cave Rock";
    private const string ShaftShaderName = "Sky Survivor/Cave Light Shaft";
    private const string ShaftMaterialPath = "Assets/Assets/Material/LightShaft.mat";
    private const string ObstaclesObjectName = "Obstacles";

    [MenuItem("Sky Survivor/Setup Endless Cave")]
    private static void SetupEndlessCave()
    {
        PlaneController plane = Object.FindObjectOfType<PlaneController>();

        if (plane == null)
        {
            EditorUtility.DisplayDialog(
                "Endless Cave",
                "No PlaneController found in the open scene. Open City.unity first.",
                "OK");
            return;
        }

        CaveGenerator generator = Object.FindObjectOfType<CaveGenerator>();

        if (generator == null)
        {
            GameObject holder = new GameObject("Cave");
            Undo.RegisterCreatedObjectUndo(holder, "Setup Endless Cave");

            holder.AddComponent<CaveSegmentPool>();
            generator = holder.AddComponent<CaveGenerator>();
        }

        UpgradeMaterial(RockMaterialPath, RockShaderName);
        UpgradeMaterial(ShaftMaterialPath, ShaftShaderName);

        SerializedObject serialized = new SerializedObject(generator);

        serialized.FindProperty("player").objectReferenceValue = plane.transform;
        serialized.FindProperty("style.rockMaterial").objectReferenceValue = Load(RockMaterialPath);
        serialized.FindProperty("style.shaftMaterial").objectReferenceValue = Load(ShaftMaterialPath);

        serialized.ApplyModifiedProperties();

        // The plane needs the cave as well - it rides the centre line rather than
        // flying straight down world +Z.
        SerializedObject serializedPlane = new SerializedObject(plane);

        serializedPlane.FindProperty("cave").objectReferenceValue = generator;
        serializedPlane.ApplyModifiedProperties();

        SetupCamera(plane.transform, generator);
        RemoveOldBuildingSystem();
        WarnIfPlaneIsTooSlow(plane, generator);

        Selection.activeGameObject = generator.gameObject;
        EditorSceneManager.MarkSceneDirty(generator.gameObject.scene);

        Debug.Log("Endless cave is set up. Press Play.", generator);
    }

    /*
     * Puts the camera on CameraFollow, detaching it first if it is still
     * parented - welded to the plane it would swing into the rock on every bend.
     */
    private static void SetupCamera(Transform aircraft, CaveGenerator generator)
    {
        // The camera is a root object now, but stay tolerant of it being re-parented.
        Camera camera = Camera.main;

        if (camera == null)
        {
            Debug.LogWarning("Endless cave: no camera tagged MainCamera, skipping the follow setup.");
            return;
        }

        Undo.RecordObject(camera.transform, "Setup Chase Camera");

        if (camera.transform.parent != null)
            Undo.SetTransformParent(camera.transform, null, "Unparent Camera");

        CameraFollow follow = camera.GetComponent<CameraFollow>();

        if (follow == null)
            follow = Undo.AddComponent<CameraFollow>(camera.gameObject);

        SerializedObject serialized = new SerializedObject(follow);

        serialized.FindProperty("target").objectReferenceValue = aircraft;
        serialized.FindProperty("cave").objectReferenceValue = generator;

        serialized.ApplyModifiedProperties();
    }

    private static Material Load(string path)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
            Debug.LogWarning("Endless cave: material missing at " + path);

        return material;
    }

    /*
     * Moves the cave materials onto the cave shaders.
     *
     * The rock's textures are generated at run time by CaveTextures and the
     * shaft is driven by vertex colours, so there is nothing to assign either of
     * them here beyond the shader itself.
     */
    private static void UpgradeMaterial(string path, string shaderName)
    {
        Material material = Load(path);

        if (material == null)
            return;

        Shader shader = Shader.Find(shaderName);

        if (shader == null)
        {
            Debug.LogWarning("Endless cave: shader '" + shaderName + "' not found, leaving " + path + " alone.");
            return;
        }

        if (material.shader == shader)
            return;

        Undo.RecordObject(material, "Setup Endless Cave");
        material.shader = shader;

        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
    }

    /*
     * Deletes what is left of the random building spawner.
     *
     * Looked up by name rather than by component type: the scripts that used to
     * be on it are gone from the project, so the object now carries nothing but
     * missing script slots and there is no type left to search for.
     */
    [MenuItem("Sky Survivor/Remove Old Building System")]
    private static void RemoveOldBuildingSystem()
    {
        GameObject obstacles = GameObject.Find(ObstaclesObjectName);

        if (obstacles == null)
        {
            // Inactive objects do not turn up in Find, so sweep the scene too.
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name == ObstaclesObjectName)
                {
                    obstacles = root;
                    break;
                }
            }
        }

        if (obstacles == null)
        {
            Debug.Log("Endless cave: no '" + ObstaclesObjectName + "' object left to remove.");
            return;
        }

        Undo.DestroyObjectImmediate(obstacles);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());

        Debug.Log("Endless cave: removed the old '" + ObstaclesObjectName + "' object.");
    }

    /*
     * The tunnel bends by MaxSlope lateral units per unit of forward travel, but
     * PlaneController carries that bend for the player now, so the stick only has
     * to pay for dodging inside the cross section. This is only here to catch a
     * setup where the plane is so slow it cannot even do that.
     */
    private static void WarnIfPlaneIsTooSlow(PlaneController plane, CaveGenerator generator)
    {
        SerializedObject serialized = new SerializedObject(plane);

        float forwardSpeed = serialized.FindProperty("forwardSpeed").floatValue;
        float strafeSpeed = serialized.FindProperty("strafeSpeed").floatValue;
        float climbSpeed = serialized.FindProperty("climbSpeed").floatValue;

        if (forwardSpeed <= 0f)
            return;

        // The rock eats into the nominal cross section, so the corridor the player
        // actually has to move around in is narrower than startWidth suggests.
        float clearance = generator.Profile.MinRadiusScale;

        WarnIfAxisIsTooSlow(plane, "strafeSpeed", strafeSpeed, forwardSpeed, generator.Path.MaxSlopeX, clearance);
        WarnIfAxisIsTooSlow(plane, "climbSpeed", climbSpeed, forwardSpeed, generator.Path.MaxSlopeY, clearance);
    }

    private static void WarnIfAxisIsTooSlow(
        PlaneController plane, string axisName, float axisSpeed, float forwardSpeed, float required, float clearance)
    {
        float available = axisSpeed / forwardSpeed * clearance;

        // The bend itself is compensated automatically, so the bar is just enough
        // authority left over to move around inside the tunnel.
        if (available >= required * 0.5f)
            return;

        Debug.LogWarning(
            $"Endless cave: the plane covers {available:0.00} units per unit forward on {axisName}. The path " +
            $"bend of {required:0.00} is carried by PlaneController.pathFollow, but this leaves the player " +
            $"almost no room to move across the tunnel. Raise PlaneController.{axisName} to about " +
            $"{required * 0.5f * forwardSpeed:0} or soften the matching sway amplitude on the Cave.",
            plane);
    }
}

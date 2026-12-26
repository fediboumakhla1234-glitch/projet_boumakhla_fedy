using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildLevel
{
    const string R = "Assets/Projet/";

    [MenuItem("Projet/Construire le niveau")]
    static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        foreach (var d in new[] { "Prefabs", "Animations", "Materials", "Scenes" })
            if (!AssetDatabase.IsValidFolder(R + d)) AssetDatabase.CreateFolder("Assets/Projet", d);
        ImportSprites();
        AddSortingLayers("Background", "Environment", "Gameplay", "Foreground");
        AddLayer("Ground"); AddLayer("Player"); AddLayer("Crate");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var unlit = new Material(Shader.Find("Sprites/Default"));
        AssetDatabase.CreateAsset(unlit, R + "Materials/SpriteUnlit.mat");
        var bouncy = Phys("Trampoline", 0.4f, 0.95f);
        var ice = Phys("Glace", 0f, 0f);

        var bg = Box("_Background"); var env = Box("_Environment");
        var inter = Box("_Interactive"); var traps = Box("_Traps"); var fg = Box("_Foreground");

        // Background and foreground
        Img(bg, "Ciel", "sky", 27, 0, "Background", 0, unlit);
        Img(bg, "Bande", "band", 27, -3.5f, "Background", 1, unlit);
        foreach (var x in new[] { 5f, 24f, 45f })
            Img(bg, "Colonne_" + x, "column", x, -1.5f, "Background", 2, unlit);
        foreach (var x in new[] { 9f, 30f, 50f })
            Img(fg, "Herbe_" + x, "tuft", x, -4.8f, "Foreground", 0, unlit);

        // Prefabs
        var p = Img(null, "Platform", "platform", 0, 0, "Environment", 1, unlit);
        Solid(p, new Vector2(3, 1));
        var platform = Save(p);
        var v = (GameObject)PrefabUtility.InstantiatePrefab(platform);
        v.name = "Platform_Variant";
        v.GetComponent<SpriteRenderer>().sprite = S("platform_grey");
        var variant = Save(v);

        var ground = new[] { new Vector2(0, 15), new Vector2(17, 33), new Vector2(35, 54) };
        for (int i = 0; i < ground.Length; i++)
        {
            float w = ground[i].y - ground[i].x;
            var g = Img(env, "Sol_" + (i + 1), "ground" + (int)w, ground[i].x + w / 2, -4.5f, "Environment", 0, unlit);
            Solid(g, new Vector2(w, 3));
        }
        var pos = new[] { new Vector2(7, -1), new Vector2(11, .5f), new Vector2(14, 2), new Vector2(21, -.5f),
                          new Vector2(29, 1), new Vector2(39.5f, -.5f), new Vector2(42.5f, 1), new Vector2(46, 2) };
        for (int i = 0; i < pos.Length; i++) Place(platform, env, "Platform_" + (i + 1), pos[i]);
        Place(variant, env, "Platform_Variant_1", new Vector2(25, 2.8f));

        Mover(inter, platform, "PlatformParent_H", new Vector2(21.5f, 1.8f), new Vector2(26.5f, 1.8f), 3f);
        Mover(inter, platform, "PlatformParent_V", new Vector2(34, -2.5f), new Vector2(34, 2f), 3f);

        // Traps: fan, moving saw, fixed saw
        var fanClip = Frames("Fan_On", "fan", "", true);
        var fan = Animated("Fan", "fan_00", fanClip, traps, 18.5f, -2.75f, unlit);
        Solid(fan, new Vector2(1.5f, .5f));
        var sawClip = Frames("Saw_On", "saw", "", true);
        var sawParent = Box("SawParent"); sawParent.transform.parent = traps.transform;
        Move(sawParent, "Saw_Move", new Vector2(27, -1.8f), new Vector2(31, -1.8f), 2f);
        var saw = Animated("Saw", "saw_00", sawClip, sawParent, 27, -1.8f, unlit);
        saw.transform.localPosition = Vector3.zero;
        Animated("Saw_Fixed", "saw_00", sawClip, traps, 41, -2.4f, unlit);

        // Fruits
        var fruits = new Dictionary<string, GameObject>();
        foreach (var f in new[] { "Apple", "Bananas", "Cherries" })
        {
            var clip = Frames(f + "_Idle", f, "", true);
            fruits[f] = Save(Animated(f, f + "_00", clip, null, 0, 0, unlit));
        }
        var group = Box("FruitGroup");
        Place(fruits["Apple"], group, "Apple", new Vector2(-1, 0));
        Place(fruits["Bananas"], group, "Bananas", new Vector2(0, 0));
        Place(fruits["Cherries"], group, "Cherries", new Vector2(1, 0));
        var groupPrefab = Save(group);
        Place(groupPrefab, inter, "FruitGroup_1", new Vector2(7, .3f));
        Place(groupPrefab, inter, "FruitGroup_2", new Vector2(46, 3.3f));
        Place(fruits["Apple"], inter, "Apple_1", new Vector2(14, 3.3f));
        Place(fruits["Bananas"], inter, "Bananas_1", new Vector2(21, .8f));
        Place(fruits["Cherries"], inter, "Cherries_1", new Vector2(29, 2.3f));
        Place(fruits["Apple"], inter, "Apple_2", new Vector2(39.5f, .8f));

        // Checkpoint
        var none = Frames("NoFlag", "noflag", "", true);
        var flagOut = Frames("FlagOut", "flagout", "", false);
        var flagIdle = Frames("FlagIdle", "flagidle", "", true);
        var cc = AnimatorController.CreateAnimatorControllerAtPath(R + "Animations/Checkpoint.controller");
        var sm = cc.layers[0].stateMachine;
        var s0 = State(sm, "No Flag", none); var s1 = State(sm, "Flag Out", flagOut); var s2 = State(sm, "Flag Idle", flagIdle);
        sm.defaultState = s0;
        After(s0, s1, 460f); // about 23 s, when the camera arrives
        After(s1, s2, 1f);
        var cp = Img(inter, "Checkpoint", "noflag_00", 52, -1, "Gameplay", 0, unlit);
        cp.AddComponent<Animator>().runtimeAnimatorController = cc;

        // Player: parent + Visual + GroundCheck
        var idle = Frames("Player_Idle", "idle", "Visual", true);
        var run = Frames("Player_Run", "run", "Visual", true);
        var pc = AnimatorController.CreateAnimatorControllerAtPath(R + "Animations/Player.controller");
        pc.AddParameter("IsRunning", AnimatorControllerParameterType.Bool);
        var psm = pc.layers[0].stateMachine;
        var a = State(psm, "Idle", idle); var b = State(psm, "Run", run); psm.defaultState = a;
        When(a, b, AnimatorConditionMode.If); When(b, a, AnimatorConditionMode.IfNot);
        var player = Box("Player"); player.transform.position = new Vector3(3, -2, 0);
        player.layer = LayerMask.NameToLayer("Player");
        var vis = Img(player, "Visual", "idle_00", 3, -2, "Gameplay", 5, unlit);
        var gc = Box("GroundCheck"); gc.transform.parent = player.transform; gc.transform.localPosition = new Vector3(0, -1, 0);
        player.AddComponent<Animator>().runtimeAnimatorController = pc;
        var col = player.AddComponent<BoxCollider2D>(); col.size = new Vector2(1.2f, 1.6f); col.offset = new Vector2(0, -.2f);
        player.AddComponent<Rigidbody2D>().freezeRotation = true;

        // Physics: crates, trampoline, ice
        var cr = Img(null, "Caisse", "crate", 0, 0, "Gameplay", 2, unlit);
        cr.layer = LayerMask.NameToLayer("Crate");
        cr.AddComponent<BoxCollider2D>().size = new Vector2(1.6f, 1.4f);
        cr.AddComponent<Rigidbody2D>();
        var crate = Save(cr);
        Place(crate, inter, "Caisse_1", new Vector2(13.6f, 0));
        Place(crate, inter, "Caisse_Trampoline", new Vector2(36.7f, 3));
        Place(crate, inter, "Caisse_Glace", new Vector2(48.2f, .6f));

        var t = Img(inter, "Trampoline", "trampoline", 36.7f, -2.125f, "Gameplay", 1, unlit);
        var tc = Solid(t, new Vector2(1.7f, .5f)); tc.offset = new Vector2(0, -.6f); tc.sharedMaterial = bouncy;
        var ic = Img(env, "Plateforme_Glace", "ice", 48.5f, -.8f, "Environment", 2, unlit);
        ic.transform.rotation = Quaternion.Euler(0, 0, -12);
        Solid(ic, new Vector2(5, .5f)).sharedMaterial = ice;
        var wall = Box("Mur_Droit"); wall.transform.parent = env.transform; wall.transform.position = new Vector3(54.5f, 0, 0);
        wall.AddComponent<BoxCollider2D>().size = new Vector2(1, 12);

        CameraPath();

        var path = R + "Scenes/Niveau.unity";
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), path);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.defaultWebScreenWidth = 960;
        PlayerSettings.defaultWebScreenHeight = 600;
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Projet", "Niveau construit. Appuyez sur Play.", "OK");
    }

    static void CameraPath()
    {
        var cam = Camera.main;
        cam.orthographic = true; cam.orthographicSize = 17; cam.transform.position = new Vector3(27, 0, -10);
        var c = new AnimationClip();
        float[] t = { 0, 6, 7, 23, 28, 29, 34 };
        float[] x = { 27, 27, 9, 45, 45, 27, 27 };
        float[] s = { 17, 17, 5.625f, 5.625f, 5.625f, 17, 17 };
        c.SetCurve("", typeof(Transform), "localPosition.x", Linear(t, x));
        c.SetCurve("", typeof(Transform), "localPosition.y", Linear(t, t.Select(_ => 0f).ToArray()));
        c.SetCurve("", typeof(Transform), "localPosition.z", Linear(t, t.Select(_ => -10f).ToArray()));
        c.SetCurve("", typeof(Camera), "orthographic size", Linear(t, s));
        Loop(c, true);
        Attach(cam.gameObject, c, "Camera_Path");
    }

    static AnimationCurve Linear(float[] t, float[] v)
    {
        var c = new AnimationCurve(t.Select((time, i) => new Keyframe(time, v[i])).ToArray());
        for (int i = 0; i < c.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.Linear);
            AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.Linear);
        }
        return c;
    }

    static void Loop(AnimationClip c, bool loop)
    {
        var s = AnimationUtility.GetAnimationClipSettings(c);
        s.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(c, s);
    }

    static void Attach(GameObject go, AnimationClip c, string name)
    {
        AssetDatabase.CreateAsset(c, R + "Animations/" + name + ".anim");
        go.AddComponent<Animator>().runtimeAnimatorController =
            AnimatorController.CreateAnimatorControllerAtPathWithClip(R + "Animations/" + name + ".controller", c);
    }

    static void Move(GameObject go, string name, Vector2 from, Vector2 to, float half)
    {
        go.transform.position = from;
        var c = new AnimationClip();
        float[] t = { 0, half, half * 2 };
        c.SetCurve("", typeof(Transform), "localPosition.x", Linear(t, new[] { from.x, to.x, from.x }));
        c.SetCurve("", typeof(Transform), "localPosition.y", Linear(t, new[] { from.y, to.y, from.y }));
        c.SetCurve("", typeof(Transform), "localPosition.z", Linear(t, new[] { 0f, 0f, 0f }));
        Loop(c, true);
        Attach(go, c, name);
    }

    static void Mover(GameObject root, GameObject prefab, string name, Vector2 from, Vector2 to, float half)
    {
        var parent = Box(name); parent.transform.parent = root.transform;
        Move(parent, name, from, to, half);
        var child = Place(prefab, parent, "Platform", from);
        child.transform.localPosition = Vector3.zero;
        parent.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
    }

    static AnimationClip Frames(string name, string prefix, string path, bool loop)
    {
        var keys = new List<ObjectReferenceKeyframe>();
        for (int i = 0; ; i++)
        {
            var sp = S(prefix + "_" + i.ToString("00"));
            if (sp == null) break;
            keys.Add(new ObjectReferenceKeyframe { time = i / 20f, value = sp });
        }
        var c = new AnimationClip { frameRate = 20 };
        AnimationUtility.SetObjectReferenceCurve(c, EditorCurveBinding.PPtrCurve(path, typeof(SpriteRenderer), "m_Sprite"), keys.ToArray());
        Loop(c, loop);
        AssetDatabase.CreateAsset(c, R + "Animations/" + name + ".anim");
        return c;
    }

    static GameObject Animated(string name, string first, AnimationClip clip, GameObject parent, float x, float y, Material m)
    {
        var go = Img(parent, name, first, x, y, "Gameplay", 3, m);
        var path = R + "Animations/" + clip.name + ".controller";
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path)
                   ?? AnimatorController.CreateAnimatorControllerAtPathWithClip(path, clip);
        go.AddComponent<Animator>().runtimeAnimatorController = ctrl;
        return go;
    }

    static AnimatorState State(AnimatorStateMachine sm, string n, Motion m) { var s = sm.AddState(n); s.motion = m; return s; }

    static void After(AnimatorState a, AnimatorState b, float exit)
    {
        var t = a.AddTransition(b); t.hasExitTime = true; t.exitTime = exit; t.duration = 0;
    }

    static void When(AnimatorState a, AnimatorState b, AnimatorConditionMode mode)
    {
        var t = a.AddTransition(b); t.hasExitTime = false; t.duration = 0; t.AddCondition(mode, 0, "IsRunning");
    }

    static GameObject Box(string n) { return new GameObject(n); }

    static Sprite S(string n) { return AssetDatabase.LoadAssetAtPath<Sprite>(R + "Sprites/" + n + ".png"); }

    static GameObject Img(GameObject parent, string name, string sprite, float x, float y, string layer, int order, Material m)
    {
        var go = Box(name);
        go.transform.position = new Vector3(x, y, 0);
        if (parent) go.transform.SetParent(parent.transform, true);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = S(sprite); r.sortingLayerName = layer; r.sortingOrder = order; r.sharedMaterial = m;
        return go;
    }

    static BoxCollider2D Solid(GameObject go, Vector2 size)
    {
        go.layer = LayerMask.NameToLayer("Ground");
        var c = go.AddComponent<BoxCollider2D>(); c.size = size; return c;
    }

    static GameObject Save(GameObject go)
    {
        var p = PrefabUtility.SaveAsPrefabAsset(go, R + "Prefabs/" + go.name + ".prefab");
        Object.DestroyImmediate(go);
        return p;
    }

    static GameObject Place(GameObject prefab, GameObject parent, string name, Vector2 at)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.position = at;
        go.transform.SetParent(parent.transform, true);
        return go;
    }

    static PhysicsMaterial2D Phys(string n, float friction, float bounce)
    {
        var m = new PhysicsMaterial2D(n) { friction = friction, bounciness = bounce };
        AssetDatabase.CreateAsset(m, R + "Materials/" + n + ".physicsMaterial2D");
        return m;
    }

    static void ImportSprites()
    {
        foreach (var file in System.IO.Directory.GetFiles(R + "Sprites", "*.png"))
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
            imp.textureShape = TextureImporterShape.Texture2D;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 16;
            imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
        }
    }

    static void AddSortingLayers(params string[] names)
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var list = tm.FindProperty("m_SortingLayers");
        foreach (var n in names)
        {
            if (SortingLayer.layers.Any(l => l.name == n)) continue;
            int i = list.arraySize;
            list.InsertArrayElementAtIndex(i);
            var e = list.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("name").stringValue = n;
            e.FindPropertyRelative("uniqueID").intValue = 1000 + i;
            tm.ApplyModifiedProperties();
        }
    }

    static void AddLayer(string n)
    {
        if (LayerMask.NameToLayer(n) >= 0) return;
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var list = tm.FindProperty("layers");
        for (int i = 8; i < list.arraySize; i++)
        {
            var e = list.GetArrayElementAtIndex(i);
            if (e.stringValue != "") continue;
            e.stringValue = n; tm.ApplyModifiedProperties(); return;
        }
    }
}

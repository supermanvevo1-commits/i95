using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurviveI95.Game;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SurviveI95.EditorTools
{
    /// <summary>
    /// The new driver's Unity side: Resources/People/newdriver.fbx as a Humanoid with its materials, and seated driving as humanoid clips
    /// with a controller (Assets/Animations/Driver). In the game Person.cs poses her live to fit each car; the clips are for scenes and
    /// characters without that, and play on any Humanoid. The poses are worked out by the same Person code against a stand-in cabin.
    /// </summary>
    public static class NewDriverSetup
    {
        const string Model = "Assets/Resources/People/newdriver.fbx", Pics = "Assets/Resources/People/newdriver/", Out = "Assets/Animations/Driver/";
        public static string Run(string what)
        {
            if (Application.isPlaying) return "ERROR stop Play mode first"; string r = "";
            if (what == "import" || what == "all") r += Import(); if (what == "clips" || what == "all") r += "\n" + Clips(); return r;
        }

        static readonly (string human, string bone)[] Map = Bones().ToArray();
        static IEnumerable<(string, string)> Bones()
        {
            foreach (var b in new[] { ("Hips", "pelvis"), ("Spine", "spine_01"), ("Chest", "spine_02"), ("UpperChest", "spine_03"), ("Neck", "neck_01"), ("Head", "head") }) yield return b;
            foreach (var (side, q) in new[] { ("Left", "_l"), ("Right", "_r") })
            {
                foreach (var (h, b) in new[] { ("Shoulder", "clavicle"), ("UpperArm", "upperarm"), ("LowerArm", "lowerarm"), ("Hand", "hand"), ("UpperLeg", "thigh"), ("LowerLeg", "calf"), ("Foot", "foot"), ("Toes", "ball"), ("Eye", "eye") }) yield return (side + h, b + q);
                foreach (var (h, b) in new[] { ("Thumb", "thumb"), ("Index", "index"), ("Middle", "middle"), ("Ring", "ring"), ("Little", "pinky") }) { int i = 1; foreach (var part in new[] { "Proximal", "Intermediate", "Distal" }) yield return ($"{side} {h} {part}", $"{b}_0{i++}{q}"); }
            }
        }

        static string Import()
        {
            foreach (var n in Directory.GetFiles(Pics, "*_n.png")) { var ti = (TextureImporter)AssetImporter.GetAtPath(n.Replace('\\', '/')); if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); } }
            var face = AssetImporter.GetAtPath(Pics + "ND_Head_c.png") as TextureImporter; if (face != null && face.maxTextureSize < 4096) { face.maxTextureSize = 4096; face.SaveAndReimport(); }
            var gloss = AssetImporter.GetAtPath(Pics + "ND_Head_s.png") as TextureImporter; if (gloss != null && gloss.sRGBTexture) { gloss.sRGBTexture = false; gloss.SaveAndReimport(); }
            var hair = AssetImporter.GetAtPath(Pics + "ND_HairCut_c.png") as TextureImporter; if (hair != null && !hair.alphaIsTransparency) { hair.alphaIsTransparency = true; hair.mipMapsPreserveCoverage = true; hair.alphaTestReferenceValue = .4f; hair.SaveAndReimport(); }
            var m = (ModelImporter)AssetImporter.GetAtPath(Model); m.animationType = ModelImporterAnimationType.Human; m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; m.optimizeGameObjects = false; m.importAnimation = false; m.importBlendShapes = true; m.importBlendShapeNormals = ModelImporterNormals.None; m.importNormals = ModelImporterNormals.Import; m.isReadable = false; m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; m.materialLocation = ModelImporterMaterialLocation.InPrefab; m.SaveAndReimport();
            // The built pose is the T-pose a Humanoid is measured from: every bone as it stands in the file.
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Model); var d = m.humanDescription;
            d.human = Map.Select(b => new HumanBone { humanName = b.human, boneName = b.bone, limit = new HumanLimit { useDefaultValues = true } }).ToArray();
            d.skeleton = go.GetComponentsInChildren<Transform>(true).Where(t => t == go.transform || t.GetComponent<Renderer>() == null).Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray();
            d.upperArmTwist = .5f; d.lowerArmTwist = .5f; d.upperLegTwist = .5f; d.lowerLegTwist = .5f; d.armStretch = .05f; d.legStretch = .05f; d.feetSpacing = 0f; d.hasTranslationDoF = false; m.humanDescription = d;
            var lit = Shader.Find("Universal Render Pipeline/Lit"); int made = 0;
            foreach (var name in go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(x => x != null).Select(x => x.name).Distinct())
            {
                string path = Pics + name + ".mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(path); if (mat == null) { mat = new Material(lit); AssetDatabase.CreateAsset(mat, path); }
                mat.shader = lit; mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Pics + name + "_c.png")); var n = AssetDatabase.LoadAssetAtPath<Texture2D>(Pics + name + "_n.png"); mat.SetTexture("_BumpMap", n); if (n != null) mat.EnableKeyword("_NORMALMAP");
                bool strands = name == "ND_HairCut" || name == "ND_Brows"; mat.SetColor("_BaseColor", name == "ND_Lashes" ? new Color(.02f, .015f, .015f) : name == "ND_Teeth" ? new Color(.85f, .82f, .77f) : name == "ND_Metal" ? new Color(.85f, .67f, .27f) : Color.white); mat.SetFloat("_Metallic", name == "ND_Metal" ? 1f : 0f); mat.SetFloat("_Smoothness", name == "ND_Eye" ? .72f : name == "ND_Metal" ? .78f : name == "ND_Teeth" ? .6f : name == "ND_Skin" || name == "ND_Head" ? .42f : strands ? .32f : name.EndsWith("_Button") ? .55f : name.StartsWith("Set2_Dress") ? .44f : name.StartsWith("Set4_Gown") ? .52f : name.StartsWith("Set5_Jacket") ? .50f : name.EndsWith("_Shoes") ? .45f : .14f); if (name.StartsWith("Set")) mat.SetFloat("_Cull", 2f);
                if (name == "ND_Lashes") mat.SetFloat("_Cull", 2f);
                var shine = AssetDatabase.LoadAssetAtPath<Texture2D>(Pics + name + "_s.png"); if (shine != null) { mat.SetTexture("_MetallicGlossMap", shine); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Smoothness", 1f); }
                if (name == "ND_Cornea") // the wet front of the eye: only its shine shows
                {
                    mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, .02f)); mat.SetFloat("_Smoothness", .96f); mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f); mat.SetFloat("_BlendModePreserveSpecular", 1f); mat.SetFloat("_SrcBlend", 1f); mat.SetFloat("_DstBlend", 10f); mat.SetFloat("_ZWrite", 0f);
                    mat.SetOverrideTag("RenderType", "Transparent"); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.EnableKeyword("_ALPHAPREMULTIPLY_ON"); mat.SetShaderPassEnabled("ShadowCaster", false); mat.renderQueue = 3000;
                }
                if (strands) { mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", .4f); mat.EnableKeyword("_ALPHATEST_ON"); mat.SetFloat("_Cull", 2f); mat.renderQueue = 2450; /* the strands bring their own backs */ } EditorUtility.SetDirty(mat);
                m.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat); made++;
            }
            AssetDatabase.SaveAssets(); m.SaveAndReimport(); var avatar = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Avatar>().FirstOrDefault();
            return avatar == null ? "ERROR no avatar" : $"avatar valid={avatar.isValid} humanoid={avatar.isHuman} bones mapped={avatar.humanDescription.human.Length} materials={made}";
        }

        // ---------------------------------------------------------------- the clips
        static Person her; static HumanPoseHandler reader; static Vector3 eye = new Vector3(0f, 1.15f, 0f), hub; static Quaternion tilt; const float Rim = .185f;

        /// <summary>A hand on the wheel of a stand-in cabin (a sedan's own measures from the driver's eyes).</summary>
        static Person.Hand OnRim(int side, float angle)
        {
            var hub = NewDriverSetup.hub; float a = angle * Mathf.Deg2Rad; Vector3 A = tilt * Vector3.back, U = tilt * Vector3.up, R = Vector3.right; var e = R * Mathf.Cos(a) + U * Mathf.Sin(a); var t = -R * Mathf.Sin(a) + U * Mathf.Cos(a); var palm = -e * Mathf.Cos(32f * Mathf.Deg2Rad) - A * Mathf.Sin(32f * Mathf.Deg2Rad); var thumb = side == 0 ? -t : t;
            return her.Reach(hub + e * Rim, side == 0 ? Vector3.Cross(palm, thumb) : Vector3.Cross(thumb, palm), palm, Person.Grip.Rim, .031f);
        }
        static Person.Hand OnLever(Vector3 at, bool ball) => her.Reach(at, new Vector3(-.15f, -.35f, 1f), new Vector3(-.12f, -1f, -.2f), ball ? new Person.Grip(52f, 56f, 58f, 60f, 26f, 34f) : new Person.Grip(44f, 48f, 50f, 52f, 26f, 30f), .02f, .8f);

        struct Pose { public float Steer, Yaw, Pitch, Breath, Lever, Clutch; public Vector3 LeverAt; public bool Ball; }
        static float nearer; // how much further forward than a taller driver she sits, so her hands reach
        static void Sit(Pose p)
        {
            var eye = NewDriverSetup.eye + Vector3.forward * nearer;
            var chest = Quaternion.Euler(-15f + p.Breath * .5f, p.Yaw * .12f, p.Steer * -1.5f); her.Torso(eye, true, Quaternion.Euler(-24f, 0f, 0f), chest, Quaternion.Euler(p.Pitch + 1f, p.Yaw, 0f)); var hip = her.Hips; Vector3 Toes(float d) => Quaternion.Euler(-d, 0f, 0f) * Vector3.forward; Vector3 Top(float d) => Quaternion.Euler(-d, 0f, 0f) * Vector3.up;
            her.Leg(1, new Vector3(.17f, eye.y - .77f, hip.z + .78f), new Vector3(.12f, 1f, .2f), Toes(44f), Top(44f)); her.Leg(0, new Vector3(-.15f, eye.y - .765f, hip.z + .75f + .07f * p.Clutch), new Vector3(-.2f, 1f, .2f), Toes(38f - 14f * p.Clutch), Top(38f - 14f * p.Clutch));
            var left = OnRim(0, 172f - p.Steer * 55f); var right = OnRim(1, 8f - p.Steer * 55f); if (p.Lever > 0f) { right = Person.Hand.Lerp(right, OnLever(p.LeverAt, p.Ball), p.Lever); right.Wrist += new Vector3(.01f, .03f, -.03f) * Mathf.Sin(p.Lever * Mathf.PI); }
            her.Arm(0, left, new Vector3(-.55f, -1f, -.15f)); her.Arm(1, right, new Vector3(.55f, -1f, Mathf.Lerp(-.15f, -.45f, p.Lever))); her.LookAt(Quaternion.Euler(p.Pitch, p.Yaw * 1.25f, 0f) * Vector3.forward);
        }

        static AnimationClip Bake(string name, float seconds, bool loop, System.Func<float, Pose> pose)
        {
            int n = Mathf.RoundToInt(seconds * 30f); var hp = new HumanPose(); var muscles = new AnimationCurve[HumanTrait.MuscleCount]; for (int i = 0; i < muscles.Length; i++) muscles[i] = new AnimationCurve(); var root = new AnimationCurve[7]; for (int i = 0; i < 7; i++) root[i] = new AnimationCurve(); var last = Quaternion.identity;
            for (int f = 0; f <= n; f++)
            {
                float t = f / 30f; Sit(pose(loop && f == n ? 0f : t)); reader.GetHumanPose(ref hp); for (int i = 0; i < muscles.Length; i++) muscles[i].AddKey(t, hp.muscles[i]); var q = hp.bodyRotation; if (Quaternion.Dot(q, last) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); last = q;
                var v = new[] { hp.bodyPosition.x, hp.bodyPosition.y, hp.bodyPosition.z, q.x, q.y, q.z, q.w }; for (int i = 0; i < 7; i++) root[i].AddKey(t, v[i]);
            }
            var clip = new AnimationClip { name = name, frameRate = 30f }; string Muscle(string m) { foreach (var s in new[] { "Left", "Right" }) foreach (var fg in new[] { "Thumb", "Index", "Middle", "Ring", "Little" }) if (m.StartsWith(s + " " + fg + " ")) return s + "Hand." + fg + "." + m.Substring((s + " " + fg + " ").Length); return m; } // Unity names the fingers' curves differently from the muscles
            for (int i = 0; i < muscles.Length; i++) AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), Muscle(HumanTrait.MuscleName[i])), Smooth(muscles[i])); var names = new[] { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" }; for (int i = 0; i < 7; i++) AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), names[i]), Smooth(root[i]));
            var set = AnimationUtility.GetAnimationClipSettings(clip); set.loopTime = loop; set.loopBlendOrientation = set.loopBlendPositionY = set.loopBlendPositionXZ = true; set.keepOriginalOrientation = set.keepOriginalPositionY = set.keepOriginalPositionXZ = true; AnimationUtility.SetAnimationClipSettings(clip, set);
            string path = Out + name + ".anim"; var old = AssetDatabase.LoadAssetAtPath<AnimationClip>(path); if (old != null) { EditorUtility.CopySerialized(clip, old); return old; } AssetDatabase.CreateAsset(clip, path); return clip;
        }
        static AnimationCurve Smooth(AnimationCurve c) { for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f); return c; }
        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        static string Clips()
        {
            Directory.CreateDirectory(Out); AssetDatabase.Refresh(); her = Person.Make("newdriver", null); if (her == null) return "ERROR no model"; var model = her.transform.GetChild(0).gameObject; var avatar = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Avatar>().First(); reader = new HumanPoseHandler(avatar, model.transform);
            try
            {
                hub = eye + new Vector3(0f, -.345f, .50f); tilt = Quaternion.Euler(-24f, 0f, 0f) * Quaternion.identity; tilt = Quaternion.Euler(24f, 0f, 0f); var auto = eye + new Vector3(.36f, -.50f, .34f); var gate = eye + new Vector3(.34f, -.47f, .36f); float Breath(float t) => Mathf.Sin(t * Mathf.PI / 2f);
                nearer = 0f; for (int i = 0; i < 30; i++) { Sit(new Pose()); nearer = Mathf.Min(.12f, nearer + Mathf.Max((her.WristNow(0) - OnRim(0, 172f).Wrist).magnitude, (her.WristNow(1) - OnRim(1, 8f).Wrist).magnitude) * .7f); }
                var clips = new Dictionary<string, AnimationClip>();
                void Add(string n, float s, bool loop, System.Func<float, Pose> p) => clips[n] = Bake(n, s, loop, p);
                Add("Drive_Idle", 8f, true, t => new Pose { Breath = Breath(t), Yaw = 3f * Mathf.Sin(t * Mathf.PI / 4f), Pitch = 1f + Mathf.Sin(t * Mathf.PI / 2f) * .6f, Steer = .025f * Mathf.Sin(t * Mathf.PI / 2f) });
                Add("Drive_SteerLeft", 4f, true, t => new Pose { Steer = -1f, Yaw = -14f, Breath = Breath(t) }); Add("Drive_SteerRight", 4f, true, t => new Pose { Steer = 1f, Yaw = 14f, Breath = Breath(t) });
                Add("Look_Center", 1f, true, t => new Pose { Pitch = 1f }); Add("Look_Left", 1f, true, t => new Pose { Yaw = -62f, Pitch = 3f }); Add("Look_Right", 1f, true, t => new Pose { Yaw = 62f, Pitch = 3f });
                // Automatic: down to the lever, straight back from P to D, and home. Manual: the clutch in, across the gate and back out.
                Add("Shift_Automatic", 1.7f, false, t => new Pose { Lever = Ease(0f, .45f, t) * (1f - Ease(1.2f, 1.65f, t)), LeverAt = auto + new Vector3(0f, 0f, Mathf.Lerp(.055f, -.055f, Ease(.55f, .95f, t))), Pitch = 1f + 9f * Ease(.1f, .4f, t) * (1f - Ease(.6f, .9f, t)) });
                Vector3 Gear(int g) => gate + new Vector3(((g - 1) / 2 - 1) * .042f, 0f, g % 2 == 1 ? .045f : -.045f);
                for (int g = 1; g < 6; g++) { Vector3 a = Gear(g), b = Gear(g + 1); Add($"Shift_Manual_{g}to{g + 1}", 1.25f, false, t => { float k = Ease(.42f, .78f, t); var at = Mathf.Abs(a.x - b.x) < .001f ? Vector3.Lerp(a, b, k) : k < .33f ? Vector3.Lerp(a, new Vector3(a.x, a.y, gate.z), k * 3f) : k < .66f ? new Vector3(Mathf.Lerp(a.x, b.x, k * 3f - 1f), a.y, gate.z) : Vector3.Lerp(new Vector3(b.x, a.y, gate.z), b, k * 3f - 2f); return new Pose { Lever = Ease(0f, .36f, t) * (1f - Ease(.84f, 1.2f, t)), LeverAt = at, Ball = true, Clutch = Ease(.18f, .38f, t) * (1f - Ease(.80f, 1.05f, t)) }; }); }
                Add("Shift_ManualRest", 4f, true, t => new Pose { Lever = 1f, LeverAt = gate, Ball = true, Breath = Breath(t) });
                AssetDatabase.SaveAssets(); Controller(clips);
                // Does the clip bring the hands back where they were asked to be? Played on the Humanoid itself and measured.
                Sit(new Pose()); Vector3 l0 = her.WristNow(0), r0 = her.WristNow(1); var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>(); anim.avatar = avatar; clips["Look_Center"].SampleAnimation(model, 0f); float dl = (her.WristNow(0) - l0).magnitude, dr = (her.WristNow(1) - r0).magnitude;
                return $"clips={clips.Count} in {Out}; seat {nearer * 100f:F1} cm nearer, wrists {(l0 - OnRim(0, 172f).Wrist).magnitude * 100f:F1} cm off the wheel; replayed through the avatar, the wrists land {dl * 100f:F1} and {dr * 100f:F1} cm from the pose";
            }
            finally { reader.Dispose(); Object.DestroyImmediate(her.gameObject); }
        }

        static AvatarMask Mask(string name, params AvatarMaskBodyPart[] on) { var m = new AvatarMask { name = name }; for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) m.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, on.Contains((AvatarMaskBodyPart)i)); string p = Out + name + ".mask"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p); return m; }

        static void Controller(Dictionary<string, AnimationClip> clips)
        {
            string path = Out + "SeatedDriver.controller"; AssetDatabase.DeleteAsset(path); var c = AnimatorController.CreateAnimatorControllerAtPath(path); c.AddParameter("Steer", AnimatorControllerParameterType.Float); c.AddParameter("Look", AnimatorControllerParameterType.Float); c.AddParameter("ShiftAutomatic", AnimatorControllerParameterType.Trigger); c.AddParameter("ShiftManual", AnimatorControllerParameterType.Trigger); c.AddParameter("Gear", AnimatorControllerParameterType.Int); c.AddParameter("HandOnShifter", AnimatorControllerParameterType.Bool);
            BlendTree Tree(string n, string by, string a, string b, string d) { var t = new BlendTree { name = n, blendParameter = by, blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(t, c); t.AddChild(clips[a], -1f); t.AddChild(clips[b], 0f); t.AddChild(clips[d], 1f); return t; }
            c.layers[0].stateMachine.AddState("Wheel").motion = Tree("Wheel", "Steer", "Drive_SteerLeft", "Drive_Idle", "Drive_SteerRight");
            AnimatorStateMachine Layer(string n, AvatarMask mask) { var sm = new AnimatorStateMachine { name = n, hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(sm, c); c.AddLayer(new AnimatorControllerLayer { name = n, avatarMask = mask, defaultWeight = 1f, blendingMode = AnimatorLayerBlendingMode.Override, stateMachine = sm }); return sm; }
            Layer("Head", Mask("HeadOnly", AvatarMaskBodyPart.Head)).AddState("Look").motion = Tree("Look", "Look", "Look_Left", "Look_Center", "Look_Right");
            var hand = Layer("Right hand and clutch", Mask("RightHandAndClutch", AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.RightFingers, AvatarMaskBodyPart.LeftLeg)); var none = hand.AddState("On the wheel"); hand.defaultState = none;
            void Shift(string clip, System.Action<AnimatorStateTransition> when) { var s = hand.AddState(clip); s.motion = clips[clip]; var go = hand.AddAnyStateTransition(s); go.duration = .08f; go.hasExitTime = false; go.canTransitionToSelf = false; when(go); var back = s.AddTransition(none); back.hasExitTime = true; back.exitTime = .93f; back.duration = .12f; }
            Shift("Shift_Automatic", t => t.AddCondition(AnimatorConditionMode.If, 0f, "ShiftAutomatic")); for (int g = 1; g < 6; g++) { int to = g + 1; Shift($"Shift_Manual_{g}to{to}", t => { t.AddCondition(AnimatorConditionMode.If, 0f, "ShiftManual"); t.AddCondition(AnimatorConditionMode.Equals, to, "Gear"); }); }
            var rest = hand.AddState("Hand on shifter"); rest.motion = clips["Shift_ManualRest"]; var inn = none.AddTransition(rest); inn.hasExitTime = false; inn.duration = .35f; inn.AddCondition(AnimatorConditionMode.If, 0f, "HandOnShifter"); var outt = rest.AddTransition(none); outt.hasExitTime = false; outt.duration = .35f; outt.AddCondition(AnimatorConditionMode.IfNot, 0f, "HandOnShifter"); EditorUtility.SetDirty(c); AssetDatabase.SaveAssets();
        }
    }
}

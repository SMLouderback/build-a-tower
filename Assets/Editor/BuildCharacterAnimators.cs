using System.Collections.Generic;
using System.IO;
using System.Linq;
using BuildATower;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BuildATower.EditorTools
{
    /// <summary>
    /// Builds Idle / Walk / Talk clips and a shared controller.
    /// One override per sprite strip. Walk uses frames 0-3 at 8 fps.
    /// Talk uses frames 1, 4, 5, 4 at 4 fps. Idle holds frame 1.
    /// </summary>
    public static class BuildCharacterAnimators
    {
        const string SpriteRoot = "Assets/Sprites/Characters";
        const string AnimRoot = "Assets/Animations/Characters";
        const string IdleName = "Tenant_Idle";
        const string WalkName = "Tenant_Walk";
        const string TalkName = "Tenant_Talk";

        [MenuItem("Tools/Tower Sim/Generate Character Animations")]
        public static void Generate()
        {
            if (!AssetDatabase.IsValidFolder(SpriteRoot))
            {
                Debug.LogWarning("No character strips at " + SpriteRoot);
                return;
            }

            var strips = Directory.GetFiles(SpriteRoot, "*.png", SearchOption.AllDirectories)
                .Select(path => path.Replace('\\', '/'))
                .Where(path => path.StartsWith(SpriteRoot + "/"))
                .OrderBy(path => path)
                .ToArray();
            if (strips.Length == 0)
            {
                Debug.LogWarning("No character PNGs under " + SpriteRoot);
                return;
            }

            EnsureFolder(AnimRoot);
            var sets = new List<VariantClips>();
            foreach (var strip in strips)
            {
                var sprites = LoadFrames(strip);
                if (sprites == null)
                    continue;
                var stem = Path.GetFileNameWithoutExtension(strip);
                var folder = Path.GetDirectoryName(strip)?.Replace('\\', '/');
                var classFolder = folder != null && folder.StartsWith(SpriteRoot + "/")
                    ? folder.Substring(SpriteRoot.Length + 1)
                    : "Misc";
                var animFolder = AnimRoot + "/" + classFolder;
                EnsureFolder(animFolder);
                sets.Add(new VariantClips
                {
                    Stem = stem,
                    Folder = animFolder,
                    Idle = SaveClip(animFolder + "/" + stem + "_Idle.anim", new[] { sprites[1] }, 1f, true),
                    Walk = SaveClip(animFolder + "/" + stem + "_Walk.anim", new[] { sprites[0], sprites[1], sprites[2], sprites[3] }, 8f, true),
                    Talk = SaveClip(animFolder + "/" + stem + "_Talk.anim", new[] { sprites[1], sprites[4], sprites[5], sprites[4] }, 4f, true)
                });
            }

            if (sets.Count == 0)
            {
                Debug.LogWarning("Character strips did not have 6 sliced frames yet. Select the PNGs and Reimport, then run this again.");
                return;
            }

            var controllerPath = AnimRoot + "/BaseTenantController.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) != null)
                AssetDatabase.DeleteAsset(controllerPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter(TowerPersonAgent.IsWalkingParam, AnimatorControllerParameterType.Bool);
            controller.AddParameter(TowerPersonAgent.IsTalkingParam, AnimatorControllerParameterType.Bool);

            var template = sets[0];
            var idle = DuplicateClip(template.Idle, IdleName);
            var walk = DuplicateClip(template.Walk, WalkName);
            var talk = DuplicateClip(template.Talk, TalkName);
            AssetDatabase.AddObjectToAsset(idle, controller);
            AssetDatabase.AddObjectToAsset(walk, controller);
            AssetDatabase.AddObjectToAsset(talk, controller);

            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Idle");
            idleState.motion = idle;
            var walkState = machine.AddState("Walk");
            walkState.motion = walk;
            var talkState = machine.AddState("Talk");
            talkState.motion = talk;
            machine.defaultState = idleState;

            Link(idleState, walkState, (AnimatorConditionMode.If, TowerPersonAgent.IsWalkingParam));
            Link(idleState, talkState,
                (AnimatorConditionMode.IfNot, TowerPersonAgent.IsWalkingParam),
                (AnimatorConditionMode.If, TowerPersonAgent.IsTalkingParam));
            Link(walkState, talkState,
                (AnimatorConditionMode.IfNot, TowerPersonAgent.IsWalkingParam),
                (AnimatorConditionMode.If, TowerPersonAgent.IsTalkingParam));
            Link(walkState, idleState,
                (AnimatorConditionMode.IfNot, TowerPersonAgent.IsWalkingParam),
                (AnimatorConditionMode.IfNot, TowerPersonAgent.IsTalkingParam));
            Link(talkState, walkState, (AnimatorConditionMode.If, TowerPersonAgent.IsWalkingParam));
            Link(talkState, idleState,
                (AnimatorConditionMode.IfNot, TowerPersonAgent.IsWalkingParam),
                (AnimatorConditionMode.IfNot, TowerPersonAgent.IsTalkingParam));

            foreach (var set in sets)
            {
                var overPath = set.Folder + "/" + set.Stem + ".overrideController";
                var over = new AnimatorOverrideController(controller);
                var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                over.GetOverrides(pairs);
                for (var i = 0; i < pairs.Count; i++)
                {
                    var source = pairs[i].Key;
                    if (source == null)
                        continue;
                    AnimationClip replacement = source.name == WalkName ? set.Walk
                        : source.name == TalkName ? set.Talk
                        : source.name == IdleName ? set.Idle
                        : null;
                    if (replacement != null)
                        pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(source, replacement);
                }

                over.ApplyOverrides(pairs);
                var existing = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overPath);
                if (existing != null)
                    AssetDatabase.DeleteAsset(overPath);
                AssetDatabase.CreateAsset(over, overPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Character animations generated for " + sets.Count + " variants.");
        }

        static Sprite[] LoadFrames(string assetPath)
        {
            var sprites = AssetDatabase.LoadAllAssetRepresentationsAtPath(assetPath)
                .OfType<Sprite>()
                .OrderBy(sprite => FrameIndex(sprite.name))
                .ToArray();
            if (sprites.Length < 6)
                return null;
            return sprites.Take(6).ToArray();
        }

        static int FrameIndex(string spriteName)
        {
            var underscore = spriteName.LastIndexOf('_');
            if (underscore < 0 || underscore == spriteName.Length - 1)
                return 0;
            return int.TryParse(spriteName.Substring(underscore + 1), out var index) ? index : 0;
        }

        static AnimationClip SaveClip(string path, Sprite[] frames, float fps, bool loop)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null)
                AssetDatabase.DeleteAsset(path);
            var clip = BuildClip(frames, fps, loop);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        static AnimationClip BuildClip(Sprite[] frames, float fps, bool loop)
        {
            var clip = new AnimationClip { frameRate = fps };
            var binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = "",
                propertyName = "m_Sprite"
            };
            var keys = new ObjectReferenceKeyframe[frames.Length];
            for (var i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i / fps,
                    value = frames[i]
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.stopTime = frames.Length / fps;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        static AnimationClip DuplicateClip(AnimationClip source, string name)
        {
            var copy = Object.Instantiate(source);
            copy.name = name;
            return copy;
        }

        static void Link(AnimatorState from, AnimatorState to, params (AnimatorConditionMode mode, string param)[] conditions)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0f;
            transition.canTransitionToSelf = false;
            for (var i = 0; i < conditions.Length; i++)
                transition.AddCondition(conditions[i].mode, 0f, conditions[i].param);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            var leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        sealed class VariantClips
        {
            public string Stem;
            public string Folder;
            public AnimationClip Idle;
            public AnimationClip Walk;
            public AnimationClip Talk;
        }
    }
}

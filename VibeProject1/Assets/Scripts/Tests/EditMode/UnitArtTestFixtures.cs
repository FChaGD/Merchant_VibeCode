using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Core.Tests
{
    /// <summary>
    /// 정비창 그림 표시 테스트 공용 준비물 - 숨긴 Animator 그림 표시(UnitArtImageView)와 공용 컨트롤러 모양(12상태)의 Override.
    /// 만든 에셋은 created에 담아 각 테스트 TearDown이 지운다.
    /// </summary>
    internal static class UnitArtTestFixtures
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>parent 아래(없으면 루트)에 그림 표시를 만든다. 프리팹 구성(UnitArt → Image + Proxy)과 같다.</summary>
        public static UnitArtImageView CreateArtView(Transform parent, out Animator animator)
        {
            var go = new GameObject("UnitArt", typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            var view = go.AddComponent<UnitArtImageView>();
            var imageGo = new GameObject("Image", typeof(RectTransform), typeof(Image));
            imageGo.transform.SetParent(go.transform, false);
            var proxyGo = new GameObject("Proxy", typeof(SpriteRenderer), typeof(Animator));
            proxyGo.transform.SetParent(go.transform, false);
            animator = proxyGo.GetComponent<Animator>();
            SetField(view, "artImage", imageGo.GetComponent<Image>());
            SetField(view, "proxyRenderer", proxyGo.GetComponent<SpriteRenderer>());
            SetField(view, "proxyAnimator", animator);
            return view;
        }

        public static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, Private).SetValue(target, value);

        // 공용 컨트롤러와 같은 모양(12상태) + 대기·걷기 Override(각 1초).
        public static AnimatorOverrideController MakeController(List<Object> created)
        {
            var baseController = new AnimatorController { name = "UnitBase" };
            created.Add(baseController);
            baseController.AddLayer("Base");
            foreach (var state in UnitAnimatorNames.States)
                baseController.layers[0].stateMachine.AddState(state).motion = Clip(created, UnitAnimatorNames.PlaceholderClipName(state), 0f);
            var aoc = new AnimatorOverrideController(baseController);
            created.Add(aoc);
            aoc[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Idle)] = Clip(created, "Idle", 1f);
            aoc[UnitAnimatorNames.PlaceholderClipName(UnitAnimatorNames.Walk)] = Clip(created, "Walk", 1f);
            return aoc;
        }

        private static AnimationClip Clip(List<Object> created, string name, float length)
        {
            var clip = new AnimationClip { name = name, frameRate = 60f };
            created.Add(clip);
            if (length > 0f)
                AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), new[]
                {
                    new ObjectReferenceKeyframe { time = 0f },
                    new ObjectReferenceKeyframe { time = length - 1f / 60f },
                });
            return clip;
        }
    }
}

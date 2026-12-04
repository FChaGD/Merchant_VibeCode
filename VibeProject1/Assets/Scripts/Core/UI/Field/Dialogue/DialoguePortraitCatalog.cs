using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 인물 그림 키 → 스프라이트(설계 140 §5.4). Encounter 테이블 Person 시트의 IllustrationKey가 키다. 대화·이벤트 화면이 같은 자산을 참조한다(인스톨러가 연결).
    /// 키가 없거나 스프라이트가 비면 화면은 Placeholder 색 사각형을 그린다 - 그림 생성 전 인물도 진행된다.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Dialogue Portrait Catalog")]
    public class DialoguePortraitCatalog : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string Key;
            public Sprite Sprite;
        }

        [SerializeField] private List<Entry> entries = new();

        public bool TryGet(string key, out Sprite sprite)
        {
            sprite = null;
            if (string.IsNullOrEmpty(key)) return false;
            foreach (var e in entries)
            {
                if (e.Key != key || e.Sprite == null) continue;
                sprite = e.Sprite;
                return true;
            }
            return false;
        }
    }
}

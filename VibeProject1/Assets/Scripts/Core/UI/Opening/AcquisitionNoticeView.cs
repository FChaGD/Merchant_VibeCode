using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 획득 안내 패널(설계 141 §5.5) - 좌측 상단에 한 줄씩 페이드 인 → 유지 → 페이드 아웃. 줄 오브젝트는 템플릿을 복제해 재사용한다(매번 생성·파괴하지 않음).
    /// 실제 시간 기준이라 디버그 배속과 무관하다.
    /// </summary>
    public class AcquisitionNoticeView : MonoBehaviour, IAcquisitionNoticeView
    {
        [SerializeField] private RectTransform list;
        [SerializeField] private CanvasGroup template;
        [SerializeField] private float fadeInSeconds = 0.4f;
        [SerializeField] private float holdSeconds = 2.2f;
        [SerializeField] private float fadeOutSeconds = 0.6f;

        private readonly List<CanvasGroup> pool = new();

        public bool IsAvailable => this != null && isActiveAndEnabled;

        public void Show(string text)
        {
            var row = Take();
            row.GetComponentInChildren<TMP_Text>(true).text = text;
            row.transform.SetAsLastSibling();
            row.gameObject.SetActive(true);
            StartCoroutine(Play(row));
        }

        private CanvasGroup Take()
        {
            foreach (var row in pool) if (!row.gameObject.activeSelf) return row;
            var created = Instantiate(template, list);
            pool.Add(created);
            return created;
        }

        private IEnumerator Play(CanvasGroup row)
        {
            yield return Fade(row, 0f, 1f, fadeInSeconds);
            for (var t = 0f; t < holdSeconds; t += GameTime.UnscaledDelta) yield return null;
            yield return Fade(row, 1f, 0f, fadeOutSeconds);
            row.gameObject.SetActive(false);
        }

        private static IEnumerator Fade(CanvasGroup group, float from, float to, float seconds)
        {
            for (var t = 0f; t < seconds; t += GameTime.UnscaledDelta)
            {
                group.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            group.alpha = to;
        }

        private void OnDisable()
        {
            foreach (var row in pool) row.gameObject.SetActive(false);
        }
    }
}

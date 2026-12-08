using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace MemoryGame
{
    public class Card : MonoBehaviour, IPointerClickHandler
    {
        public int SymbolId { get; private set; }
        public bool IsFaceUp { get; private set; }
        public bool IsMatched { get; private set; }
        public event Action<Card> OnClicked;

        private RectTransform rect;
        private GameObject backObj;
        private GameObject frontObj;
        private Image backImage;
        private Image frontImage;
        private Image faceImage;

        // 14 pairs: ranks 1..13 (A,2..10,J,Q,K) + joker
        public const int PairCount = 14;
        private static readonly string[] Ranks =
            { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "JOKER" };
        private static readonly string[] Suits = { "♠", "♥", "♦", "♣" };

        public static bool IsJoker(int symbolId) => symbolId == 13;

        private const float UI_SCALE = 90f; // 1 world unit = 90 px

        // 配り出し元: 画面下部中央のデッキ位置 (px)
        private static readonly Vector2 DeckPos = new Vector2(0f, -430f);

        public bool IsDealing { get; private set; }

        public static Card Create(Vector3 pos, float size, int symbolId, int suitId)
        {
            var root = GameManager.Instance.CardRoot;
            var go = new GameObject("Card_" + symbolId);
            go.transform.SetParent(root, false);
            var card = go.AddComponent<Card>();
            card.SymbolId = symbolId;
            card.BuildUI(size * UI_SCALE, symbolId, suitId, IsJoker(symbolId));
            // 最初はデッキ位置に小さく置き、DealTo() で指定位置へ動かす
            card.rect.anchoredPosition = DeckPos;
            card.rect.localScale = new Vector3(0.55f, 0.55f, 1f);
            return card;
        }

        // 配りアニメーション: delay 秒後に target へイーズアウトで移動
        public void DealTo(Vector3 target, float delay, float duration)
        {
            IsDealing = true;
            StartCoroutine(DealRoutine(target * UI_SCALE, delay, duration));
        }

        // アニメーションなしで即座に指定位置へ配置
        public void PlaceImmediately(Vector3 target)
        {
            rect.anchoredPosition = target * UI_SCALE;
            rect.localScale = Vector3.one;
            IsDealing = false;
        }

        private System.Collections.IEnumerator DealRoutine(Vector2 target, float delay, float duration)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);

            Vector2 start = rect.anchoredPosition;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                float e = 1f - (1f - k) * (1f - k); // ease-out quad
                rect.anchoredPosition = Vector2.Lerp(start, target, e);
                rect.localScale = Vector3.Lerp(new Vector3(0.55f, 0.55f, 1f), Vector3.one, e);
                yield return null;
            }
            rect.anchoredPosition = target;
            rect.localScale = Vector3.one;
            IsDealing = false;
        }

        // Trump-style card face: white face with dark outline, rank+suit in the
        // top-left and bottom-right (rotated) corners, big suit pip in the center.
        private void BuildUI(float pxSize, int symbolId, int suitId, bool joker)
        {
            float w = pxSize * 0.78f;   // trump aspect: taller than wide
            float h = pxSize * 1.06f;

            rect = gameObject.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(w, h);
            rect.localScale = Vector3.one;

            var white = GameManager.WhiteSprite;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // --- Back: navy card back with a light frame ---
            backObj = new GameObject("Back");
            backObj.transform.SetParent(transform, false);
            backImage = backObj.AddComponent<Image>();
            backImage.sprite = white;
            backImage.color = new Color(0.13f, 0.2f, 0.45f);
            FitStretch(backObj);
            var backFrame = MakeImage("Frame", backObj.transform, white, new Color(0.9f, 0.92f, 1f));
            FitInset(backFrame.gameObject, 5f);
            var backInner = MakeImage("Inner", backFrame.transform, white, new Color(0.2f, 0.3f, 0.6f));
            FitInset(backInner.gameObject, 3f);

            // --- Front: dark outline + white face ---
            frontObj = new GameObject("Front");
            frontObj.transform.SetParent(transform, false);
            frontImage = frontObj.AddComponent<Image>();
            frontImage.sprite = white;
            frontImage.color = new Color(0.22f, 0.22f, 0.27f); // outline
            FitStretch(frontObj);
            var face = MakeImage("Face", frontObj.transform, white, new Color(0.98f, 0.97f, 0.94f));
            faceImage = face;
            FitInset(face.gameObject, 3f);

            // Red suits: ♥ ♦ ; black suits: ♠ ♣
            Color ink = joker
                ? new Color(0.8f, 0.12f, 0.12f)
                : (suitId % 4 == 1 || suitId % 4 == 2)
                    ? new Color(0.78f, 0.12f, 0.12f)
                    : new Color(0.12f, 0.12f, 0.15f);

            // Joker: two ★ marks in the corners, "JOKER" text in the center
            string rank = joker ? "★" : Ranks[symbolId];
            string suit = joker ? "" : Suits[suitId % Suits.Length];

            MakeCornerLabel("CornerTL", face.transform, rank, suit, ink, font, h, joker, false);
            MakeCornerLabel("CornerBR", face.transform, rank, suit, ink, font, h, joker, true);

            // Center: big rank number (joker shows "JOKER")
            var pipObj = new GameObject("Pip");
            pipObj.transform.SetParent(face.transform, false);
            var pip = pipObj.AddComponent<Text>();
            pip.font = font;
            pip.text = joker ? "JOKER" : Ranks[symbolId];
            pip.fontSize = Mathf.RoundToInt(h * (joker ? 0.22f : 0.46f));
            pip.color = ink;
            pip.alignment = TextAnchor.MiddleCenter;
            var pipRt = pipObj.GetComponent<RectTransform>();
            pipRt.anchorMin = pipRt.anchorMax = new Vector2(0.5f, joker ? 0.5f : 0.56f);
            pipRt.sizeDelta = new Vector2(w, h * 0.5f);

            // Center suit symbol under the number
            if (!joker)
            {
                var csObj = new GameObject("CenterSuit");
                csObj.transform.SetParent(face.transform, false);
                var cs = csObj.AddComponent<Text>();
                cs.font = font;
                cs.text = Suits[suitId % Suits.Length];
                cs.fontSize = Mathf.RoundToInt(h * 0.24f);
                cs.color = ink;
                cs.alignment = TextAnchor.MiddleCenter;
                var csRt = csObj.GetComponent<RectTransform>();
                csRt.anchorMin = csRt.anchorMax = new Vector2(0.5f, 0.28f);
                csRt.sizeDelta = new Vector2(w, h * 0.3f);
            }

            frontObj.SetActive(false);
        }

        private static void MakeCornerLabel(string name, Transform parent, string rank, string suit,
            Color ink, Font font, float h, bool joker, bool rotated)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(h * (joker ? 0.42f : 0.34f), h * 0.46f);
            rt.anchoredPosition = rotated
                ? new Vector2(h * 0.27f, -h * 0.31f)
                : new Vector2(-h * 0.27f, h * 0.31f);
            if (rotated) rt.localEulerAngles = new Vector3(0, 0, 180f);

            var rankObj = new GameObject("Rank");
            rankObj.transform.SetParent(go.transform, false);
            var rrt = rankObj.AddComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0, 0.5f);
            rrt.anchorMax = new Vector2(1, 1);
            rrt.offsetMin = rrt.offsetMax = Vector2.zero;
            var t = rankObj.AddComponent<Text>();
            t.text = rank;
            t.font = font;
            t.color = ink;
            t.alignment = TextAnchor.MiddleCenter;
            t.fontSize = Mathf.RoundToInt(h * 0.26f);

            var suitObj = new GameObject("Suit");
            suitObj.transform.SetParent(go.transform, false);
            var srt = suitObj.AddComponent<RectTransform>();
            srt.anchorMin = new Vector2(0, 0);
            srt.anchorMax = new Vector2(1, 0.5f);
            srt.offsetMin = srt.offsetMax = Vector2.zero;
            var st = suitObj.AddComponent<Text>();
            st.text = suit;
            st.font = font;
            st.color = ink;
            st.alignment = TextAnchor.MiddleCenter;
            st.fontSize = Mathf.RoundToInt(h * (joker ? 0.11f : 0.19f));
        }

        private static Image MakeImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            return img;
        }

        private static void FitStretch(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void FitInset(GameObject go, float inset)
        {
            var rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (IsMatched) return;
            OnClicked?.Invoke(this);
        }

        public void FlipFaceUp()
        {
            if (IsFaceUp) return;
            IsFaceUp = true;
            StopAllCoroutines();
            StartCoroutine(FlipRoutine(true));
        }

        public void FlipFaceDown()
        {
            if (!IsFaceUp) return;
            IsFaceUp = false;
            StopAllCoroutines();
            StartCoroutine(FlipRoutine(false));
        }

        private System.Collections.IEnumerator FlipRoutine(bool toFaceUp)
        {
            float half = GameManager.Instance.cardFlipSpeed * 0.5f;
            float t = 0f;
            while (t < half)
            {
                t += Time.deltaTime;
                float s = Mathf.Lerp(1f, 0.05f, t / half);
                rect.localScale = new Vector3(s, 1f, 1f);
                yield return null;
            }
            backObj.SetActive(!toFaceUp);
            frontObj.SetActive(toFaceUp);
            t = 0f;
            while (t < half)
            {
                t += Time.deltaTime;
                float s = Mathf.Lerp(0.05f, 1f, t / half);
                rect.localScale = new Vector3(s, 1f, 1f);
                yield return null;
            }
            rect.localScale = Vector3.one;
        }

        // Matched cards are tinted by who took the pair: player = green, NPC = yellow.
        public void SetMatched(Color ownerColor)
        {
            IsMatched = true;
            faceImage.color = ownerColor;
            var imgs = GetComponentsInChildren<Image>();
            foreach (var img in imgs) img.raycastTarget = false;
        }
    }
}

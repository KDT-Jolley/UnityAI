using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MemoryGame
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        // UI parent that all cards are created under (set up by EnsureCanvas)
        public RectTransform CardRoot { get; private set; }
        public RectTransform CanvasRoot { get; private set; }

        public int Moves { get; private set; }
        public float Elapsed { get { return Time.time - startTime; } }
        private float startTime;

        private static Sprite whiteSprite;
        public static Sprite WhiteSprite
        {
            get
            {
                if (whiteSprite == null)
                {
                    var tex = new Texture2D(1, 1);
                    tex.SetPixel(0, 0, Color.white);
                    tex.Apply();
                    whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
                }
                return whiteSprite;
            }
        }

        [Header("Game Settings")]
        public int rows = 4;
        public int cols = 7; // 4x7 = 28 cards = 14 pairs (A,2..10,J,Q,K + JOKER)
        public float cardFlipSpeed = 0.3f;
        public float matchDelay = 1.0f;
        public float mismatchDelay = 1.5f;

        [Header("Deal Animation")]
        public bool dealAnimation = true;   // ゲーム開始時にカードを配るアニメーション
        public float dealStagger = 0.06f;   // 1枚ずつの配り間隔
        public float dealDuration = 0.45f;  // 1枚の移動時間

        public enum TurnOwner { Player, Npc }

        private List<Card> allCards = new List<Card>();
        private List<Card> faceUpCards = new List<Card>();
        private int matchedPairs = 0;
        private int playerPairs = 0;
        private int npcPairs = 0;
        private int totalPairs;
        private bool inputLocked = false;
        private bool gameCompleted = false; // clear判定: fires OnGameComplete exactly once
        private NpcOpponent npc;

        public TurnOwner CurrentTurn { get; private set; } = TurnOwner.Player;

        // Events for UI
        public System.Action<int, int> OnMatch;
        public System.Action<int, int> OnMismatch;
        public System.Action OnGameComplete;
        public System.Action<Card, TurnOwner> OnCardRevealed;
        public System.Action<TurnOwner> OnTurnChanged;

        // Read-only view of the board (used by NpcOpponent)
        public IReadOnlyList<Card> AllCards { get { return allCards; } }

        private void Awake()
        {
            Instance = this;
            if ((rows * cols) % 2 != 0) cols += 1; // pairs need an even cell count
            totalPairs = (rows * cols) / 2;
            // Build the canvas here (not only in StartNewGame) so HUD text created
            // in other components' Awake runs is parented under a Canvas and
            // actually renders on screen. EnsureCanvas is idempotent.
            EnsureCanvas();
            EnsureEventSystem();
        }

        public void StartNewGame()
        {
            StopAllCoroutines(); // cancel any pending pair resolution
            EnsureCanvas();
            EnsureEventSystem();
            EnsureNpc();
            ClearBoard();
            CreateBoard();
            matchedPairs = 0;
            playerPairs = 0;
            npcPairs = 0;
            Moves = 0;
            startTime = Time.time;
            inputLocked = false;
            gameCompleted = false;
            npc.ResetMemory();
            CurrentTurn = TurnOwner.Player;
            OnTurnChanged?.Invoke(CurrentTurn);
        }

        private void EnsureNpc()
        {
            if (npc != null) return;
            var npcGO = new GameObject("NpcOpponent");
            npcGO.transform.SetParent(transform, false);
            npc = npcGO.AddComponent<NpcOpponent>();
        }

        private void EnsureCanvas()
        {
            if (CardRoot != null) return;

            var canvasGO = new GameObject("GameCanvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasRoot = canvasGO.transform as RectTransform;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasGO.AddComponent<GraphicRaycaster>();

            var rootGO = new GameObject("CardsRoot");
            rootGO.transform.SetParent(canvasGO.transform, false);
            CardRoot = rootGO.AddComponent<RectTransform>();
        }

        private void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var esGO = new GameObject("EventSystem");
            esGO.transform.SetParent(transform, false);
            esGO.AddComponent<EventSystem>();
            esGO.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }

        private void ClearBoard()
        {
            foreach (var card in allCards)
            {
                if (card != null) Destroy(card.gameObject);
            }
            allCards.Clear();
            faceUpCards.Clear();
        }

        private void CreateBoard()
        {
            int totalCards = rows * cols;
            int symbolCount = totalCards / 2;

            // Create pairs of symbols
            List<int> symbols = new List<int>();
            for (int i = 0; i < symbolCount; i++)
            {
                symbols.Add(i);
                symbols.Add(i);
            }

            // Shuffle
            for (int i = symbols.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (symbols[i], symbols[j]) = (symbols[j], symbols[i]);
            }

            // Create cards in grid
            float cardSize = 1.5f;
            float spacing = 0.2f;
            float startX = -(cols - 1) * (cardSize + spacing) / 2f;
            float startY = (rows - 1) * (cardSize + spacing) / 2f;

            int index = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Vector3 pos = new Vector3(
                        startX + c * (cardSize + spacing),
                        startY - r * (cardSize + spacing),
                        0f
                    );

                    var card = Card.Create(pos, cardSize, symbols[index], symbols[index] % 4);
                    card.OnClicked += OnCardClicked;
                    allCards.Add(card);

                    // 配りアニメーション: デッキから1枚ずつ順に指定位置へ移動
                    if (dealAnimation)
                        card.DealTo(pos, index * dealStagger, dealDuration);
                    else
                        card.PlaceImmediately(pos);

                    index++;
                }
            }
        }

        private void OnCardClicked(Card card)
        {
            if (gameCompleted || inputLocked) return;
            if (allCards.Exists(c => c != null && c.IsDealing)) return; // 配り中はクリック無効
            if (CurrentTurn != TurnOwner.Player) return; // NPC's turn: block clicks
            if (card.IsMatched || card.IsFaceUp) return;
            if (faceUpCards.Count >= 2) return;

            card.FlipFaceUp();
            OnCardRevealed?.Invoke(card, CurrentTurn);
            faceUpCards.Add(card);

            if (faceUpCards.Count == 2)
            {
                inputLocked = true;
                StartCoroutine(ResolvePair(TurnOwner.Player));
            }
        }

        private IEnumerator ResolvePair(TurnOwner turn)
        {
            yield return new WaitForSeconds(cardFlipSpeed + 0.5f);

            // Safety guard: never index an empty list (would kill the coroutine
            // and leave inputLocked stuck at true = frozen game).
            if (faceUpCards.Count < 2)
            {
                inputLocked = false;
                if (CurrentTurn == TurnOwner.Npc)
                {
                    CurrentTurn = TurnOwner.Player;
                    OnTurnChanged?.Invoke(CurrentTurn);
                }
                yield break;
            }

            Card a = faceUpCards[0];
            Card b = faceUpCards[1];

            // Cards may have been destroyed by a restart mid-coroutine.
            if (a == null || b == null)
            {
                faceUpCards.Clear();
                inputLocked = false;
                yield break;
            }

            Moves++;

            bool matched = a.SymbolId == b.SymbolId;

            if (matched)
            {
                Color ownerColor = (turn == TurnOwner.Player)
                    ? new Color(0.35f, 0.8f, 0.4f)  // 玩家成功: 緑
                    : new Color(0.95f, 0.8f, 0.25f); // NPC成功: 黄
                a.SetMatched(ownerColor);
                b.SetMatched(ownerColor);
                matchedPairs++;
                if (turn == TurnOwner.Player) playerPairs++; else npcPairs++;
                OnMatch?.Invoke(a.SymbolId, b.SymbolId);
                faceUpCards.Clear();

                if (matchedPairs >= totalPairs)
                {
                    inputLocked = false;
                    CompleteGame(); // クリア判定
                    yield break;
                }
            }
            else
            {
                OnMismatch?.Invoke(a.SymbolId, b.SymbolId);
                yield return new WaitForSeconds(mismatchDelay);
                a.FlipFaceDown();
                b.FlipFaceDown();
                faceUpCards.Clear();
            }

            // Matched pair earns another turn; otherwise pass to the other side.
            if (!matched)
            {
                CurrentTurn = (turn == TurnOwner.Player) ? TurnOwner.Npc : TurnOwner.Player;
                OnTurnChanged?.Invoke(CurrentTurn);
            }

            inputLocked = false;

            if (CurrentTurn == TurnOwner.Npc)
            {
                StartCoroutine(NpcTurnRoutine());
            }
        }

        private IEnumerator NpcTurnRoutine()
        {
            inputLocked = true;

            if (npc == null)
            {
                EnsureNpc();
            }

            yield return new WaitForSeconds(npc.thinkDelay);

            Card a, b;
            if (!npc.TryChoosePair(out a, out b) || a == null || b == null)
            {
                // NPC cannot move (board exhausted): hand the turn back so the
                // game never deadlocks with inputLocked stuck on.
                faceUpCards.Clear();
                inputLocked = false;
                CurrentTurn = TurnOwner.Player;
                OnTurnChanged?.Invoke(CurrentTurn);
                yield break;
            }

            // Register the NPC's picks so ResolvePair sees the same two cards.
            faceUpCards.Clear();
            faceUpCards.Add(a);
            faceUpCards.Add(b);

            a.FlipFaceUp();
            OnCardRevealed?.Invoke(a, TurnOwner.Npc);
            yield return new WaitForSeconds(npc.flipPause);

            b.FlipFaceUp();
            OnCardRevealed?.Invoke(b, TurnOwner.Npc);

            yield return new WaitForSeconds(npc.flipPause);

            // inputLocked stays true until ResolvePair finishes; releasing it
            // here let the player click mid-NPC-turn and corrupted the state.
            StartCoroutine(ResolvePair(TurnOwner.Npc));
        }

        // クリア判定: all pairs matched. Guarded so OnGameComplete fires exactly once.
        private void CompleteGame()
        {
            if (gameCompleted) return;
            gameCompleted = true;
            inputLocked = true; // board is finished; no more input
            StopAllCoroutines(); // cancel any pending NPC turn
            Debug.Log($"CLEAR: player={playerPairs} npc={npcPairs} moves={Moves} time={Elapsed:F1}s");
            OnGameComplete?.Invoke();
        }

        public bool IsGameComplete => gameCompleted;

        public int GetMatchedPairs() => matchedPairs;
        public int GetTotalPairs() => totalPairs;
        public int GetPlayerPairs() => playerPairs;
        public int GetNpcPairs() => npcPairs;
    }
}

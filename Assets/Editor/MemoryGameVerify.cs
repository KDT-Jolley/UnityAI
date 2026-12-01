using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using MemoryGame;

// Batch-mode verification: builds the board the same way the runtime bootstrap
// does and checks card count / symbol pairing, then exits.
public static class MemoryGameVerify
{
    [MenuItem("Tools/Verify MemoryGame")]
    public static void Verify()
    {
        var go = new GameObject("VerifyGame");
        try
        {
            var gm = go.AddComponent<GameManager>();
            var hud = go.AddComponent<GameHud>();
            gm.StartNewGame();

            var cards = go.GetComponentsInChildren<Card>();
            var npc = go.GetComponentInChildren<NpcOpponent>();
            var counts = new Dictionary<int, int>();
            foreach (var c in cards)
            {
                if (counts.ContainsKey(c.SymbolId)) counts[c.SymbolId]++;
                else counts[c.SymbolId] = 1;
            }

            bool pairsOk = counts.Count == gm.GetTotalPairs();
            foreach (var kv in counts)
                if (kv.Value != 2) pairsOk = false;

            bool hudOk = gm.CanvasRoot != null &&
                         go.GetComponentsInChildren<Text>().Length > 0;

            // NPC exists and can pick a valid pair from the fresh board
            bool npcOk = npc != null && gm.CurrentTurn == GameManager.TurnOwner.Player;
            if (npcOk)
            {
                Card a, b;
                npcOk = npc.TryChoosePair(out a, out b) &&
                        a != null && b != null && a != b &&
                        !a.IsMatched && !b.IsMatched;
            }

            // Clear判定 (clear detection): OnGameComplete must fire exactly once
            // even if the completion path is triggered repeatedly.
            int completeCount = 0;
            gm.OnGameComplete += () => completeCount++;
            var completeMethod = typeof(GameManager).GetMethod("CompleteGame",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            bool clearOk = completeMethod != null;
            if (clearOk)
            {
                completeMethod.Invoke(gm, null);
                completeMethod.Invoke(gm, null); // second call must be a no-op
                clearOk = gm.IsGameComplete && completeCount == 1;
            }

            Debug.Log($"VERIFY_RESULT cards={cards.Length} expected={gm.rows * gm.cols} " +
                      $"pairsOk={pairsOk} hudOk={hudOk} npcOk={npcOk} clearOk={clearOk}");
        }
        catch (System.Exception e)
        {
            Debug.LogError("VERIFY_FAILED " + e);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }

        EditorApplication.Exit(0);
    }
}

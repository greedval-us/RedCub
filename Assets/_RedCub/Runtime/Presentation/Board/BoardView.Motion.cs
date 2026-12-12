using System;
using System.Collections;
using System.Collections.Generic;
using RedCub.Application;
using RedCub.Domain;
using UnityEngine;

namespace RedCub.Presentation
{
    public sealed partial class BoardView
    {
        private const float PulseDuration = .12f;
        private readonly Slide[] slides = new Slide[BoardState.Size * BoardState.Size];
        private readonly List<TurnEvent> damage = new List<TurnEvent>();
        private readonly List<Tile> pulsing = new List<Tile>();

        private struct Slide
        {
            public int Id;
            public Cell From;
            public Cell To;
            public int Distance;
            public TurnEvent Crossing;
            public float CrossingDistance;
            public TurnEvent Collision;
            public bool Arrived;
        }

        private static int Distance(Cell from, Cell to) => Math.Abs(from.X - to.X) + Math.Abs(from.Y - to.Y);
        private static float SlideDuration(int cells) => .078f + .022f * cells;

        // The solver reports one cell at a time for each block. Group consecutive steps
        // so every lane can slide together while collisions still follow solver order.
        private int CollectSlides(MoveResult movement, out int longest)
        {
            damage.Clear();
            int count = 0;
            longest = 0;
            foreach (var step in movement.Events)
            {
                if (step.Kind == TurnEventKind.DamageObstacle || step.Kind == TurnEventKind.DestroyObstacle)
                {
                    damage.Add(step);
                    continue;
                }
                if (count == 0 || slides[count - 1].Id != step.BlockId)
                    slides[count++] = new Slide { Id = step.BlockId, From = step.From };
                ref var slide = ref slides[count - 1];
                slide.To = step.To;
                slide.Distance = Distance(slide.From, slide.To);
                longest = Math.Max(longest, slide.Distance);
                if (step.Kind == TurnEventKind.TransformColor)
                {
                    slide.Crossing = step;
                    slide.CrossingDistance = Distance(slide.From, step.From) + .5f;
                }
                else if (step.Kind != TurnEventKind.Move)
                {
                    slide.Collision = step;
                }
            }
            return count;
        }

        private IEnumerator Animate(SessionTurn turn, Action finished)
        {
            int count = CollectSlides(turn.Movement, out var longest);
            float slideDuration = SlideDuration(longest);
            int lastWave = damage.Count > 0 ? damage[damage.Count - 1].Wave : 0;
            float waveInterval = Mathf.Min(.04f, .10f / Math.Max(1, lastWave));
            float spawnTime = slideDuration + lastWave * waveInterval;
            // StartCoroutine runs up to the first yield on the caller's frame. A bounded
            // first sample visibly acknowledges a swipe even after a very slow frame.
            float elapsed = Mathf.Clamp(Time.unscaledDeltaTime, 1f / 240f, 1f / 60f);
            int nextDamage = 0;
            while (true)
            {
                for (int i = 0; i < count; i++) Advance(ref slides[i], elapsed);

                while (nextDamage < damage.Count && elapsed >= slideDuration + damage[nextDamage].Wave * waveInterval)
                    HitObstacle(damage[nextDamage++]);
                if (elapsed >= spawnTime) break;
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            if (turn.Spawn != null)
                Pulse(Show(new PlacedBlock(turn.Spawn.To, turn.Spawn.ResultBlock)), true);
            ApplyBoard(turn.Board, false);
            // Pulse and burst lifetimes belong to the view. They can finish while
            // the player starts the next slide, without holding the input lock.
            Busy = false;
            finished?.Invoke();
        }

        private void Advance(ref Slide slide, float elapsed)
        {
            if (slide.Arrived || !tiles.TryGetValue(slide.Id, out var tile)) return;
            float remaining = 1f - Mathf.Clamp01(elapsed / SlideDuration(slide.Distance));
            float progress = 1f - remaining * remaining;
            tile.Rect.anchoredPosition = Vector2.LerpUnclamped(Position(slide.From), Position(slide.To), progress);
            if (slide.Crossing != null && slide.Distance * progress >= slide.CrossingDistance)
            {
                Apply(tile, slide.Crossing.ResultBlock);
                slide.Crossing = null;
            }
            if (remaining > 0) return;
            slide.Arrived = true;
            var hit = slide.Collision;
            if (hit == null) return;
            Remove(hit.BlockId);
            if (hit.Kind == TurnEventKind.Disappear)
            {
                Remove(hit.OtherId);
                impacts.Burst(Position(hit.To), cellSize, PairAccent(hit.PairColor), Time.unscaledTime);
            }
            else if (tiles.TryGetValue(hit.OtherId, out var target))
            {
                Apply(target, hit.ResultBlock);
                Pulse(target);
            }
        }

        private static Color PairAccent(int color)
        {
            switch (color)
            {
                case 0: return new Color32(20, 123, 211, 255);
                case 1: return new Color32(195, 119, 10, 255);
                default: return new Color32(148, 54, 203, 255);
            }
        }

        private void HitObstacle(TurnEvent hit)
        {
            if (!tiles.TryGetValue(hit.BlockId, out var tile)) return;
            impacts.Burst(Position(hit.To), cellSize, new Color32(192, 62, 46, 255), Time.unscaledTime);
            if (hit.Kind == TurnEventKind.DestroyObstacle) Remove(hit.BlockId);
            else
            {
                Apply(tile, hit.ResultBlock);
                Pulse(tile);
            }
        }

        private void Pulse(Tile tile, bool spawning = false)
        {
            if (tile.PulseStart < 0) pulsing.Add(tile);
            tile.PulseStart = Time.unscaledTime;
            tile.IsSpawning = spawning;
            tile.Rect.localScale = spawning ? Vector3.one * .62f : Vector3.one;
        }

        private void LateUpdate()
        {
            if (impacts == null) return;
            float now = Time.unscaledTime;
            impacts.SetTime(now);
            for (int i = pulsing.Count - 1; i >= 0; i--)
            {
                var tile = pulsing[i];
                float t = Mathf.Clamp01((now - tile.PulseStart) / PulseDuration);
                float scale = 1f + .12f * Mathf.Sin(t * Mathf.PI);
                if (tile.IsSpawning) scale -= .38f * (1f - t) * (1f - t);
                tile.Rect.localScale = Vector3.one * scale;
                if (t >= 1f)
                {
                    tile.PulseStart = -1f;
                    pulsing.RemoveAt(i);
                }
            }
        }
    }
}

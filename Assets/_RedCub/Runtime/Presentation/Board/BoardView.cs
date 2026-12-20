using System;
using System.Collections.Generic;
using RedCub.Application;
using RedCub.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RedCub.Presentation
{
    public sealed partial class BoardView : MonoBehaviour
    {
        private sealed class Tile
        {
            public RectTransform Rect;
            public Image Face;
            public Image Cue;
            public TextMeshProUGUI Number;
            public Block Block;
            public float PulseStart = -1f;
            public bool IsSpawning;
        }

        private readonly Dictionary<int, Tile> tiles = new Dictionary<int, Tile>();
        private readonly HashSet<int> occupied = new HashSet<int>();
        private readonly List<int> removed = new List<int>();
        private readonly Stack<Tile> spareTiles = new Stack<Tile>(BoardState.Size * BoardState.Size);
        private VisualTheme theme;
        private RectTransform tileLayer;
        private RectTransform spareLayer;
        private float cellSize;
        private BoardState committed;
        private BoardImpactGraphic impacts;
        private bool interrupted;

        public bool Busy { get; private set; }

        public void Initialize(VisualTheme value, float width, BoardState board, bool spectrum, int spectrumBoundary = 2)
        {
            theme = value;
            cellSize = width / BoardState.Size;
            var root = (RectTransform)transform;
            var bounds = new Rect(0, 0, width, width);
            var cells = EndlessView.RectNode("Board pockets", root, bounds);
            var marks = EndlessView.RectNode("Pocket centers", root, bounds);
            var pocketSprite = theme.Get("cell");
            var markSprite = theme.Get("cue-0");
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    var rect = new Rect(x * cellSize, y * cellSize, cellSize, cellSize);
                    EndlessView.Picture($"Cell {x} {y}", cells, pocketSprite, rect);
                    // The centers share one texture layer so uGUI can batch the entire grid.
                    var inset = cellSize * .445f;
                    var mark = EndlessView.Picture("Pocket center", marks, markSprite,
                        new Rect(rect.x + inset, rect.y + inset, cellSize - 2 * inset, cellSize - 2 * inset));
                    mark.color = new Color32(144, 110, 66, 76);
                }
            }

            tileLayer = EndlessView.RectNode("Tiles", root, bounds);
            spareLayer = EndlessView.RectNode("Tile reserve", root, bounds);
            spareLayer.gameObject.SetActive(false);
            for (int i = 0; i < BoardState.Size * BoardState.Size; i++) spareTiles.Push(BuildTile());
            impacts = EndlessView.RectNode("Board impacts", root, bounds).gameObject.AddComponent<BoardImpactGraphic>();
            impacts.raycastTarget = false;
            if (spectrum)
            {
                var boundary = EndlessView.RectNode("Spectrum boundary", root,
                    new Rect(cellSize * spectrumBoundary - 6, -4, 12, width + 8));
                EndlessView.Picture("Prismatic ribbon", boundary, theme.Get("spectrum-ribbon"), new Rect(0, 0, 12, width + 8));
            }
            Sync(board);
        }

        private Vector2 Position(Cell cell) => new Vector2((cell.X + .5f) * cellSize, -(cell.Y + .5f) * cellSize);

        private Tile BuildTile()
        {
            var face = EndlessView.Picture("Tile", spareLayer, null, new Rect(0, 0, cellSize, cellSize));
            var rect = face.rectTransform;
            rect.pivot = new Vector2(.5f, .5f);

            var number = EndlessView.Label("Number", rect, "", theme.display,
                new Rect(cellSize * .08f, cellSize * .10f, cellSize * .84f, cellSize * .79f),
                cellSize * .56f, Color.white, TextAlignmentOptions.Center);
            number.margin = Vector4.zero;

            var cue = EndlessView.Picture("Color cue", rect, null,
                new Rect(cellSize * .665f, cellSize * .14f, cellSize * .205f, cellSize * .205f));
            return new Tile { Rect = rect, Face = face, Number = number, Cue = cue };
        }

        private Tile Show(PlacedBlock placed)
        {
            var tile = spareTiles.Pop();
            tile.Rect.name = "Tile " + placed.Block.Id;
            tile.Rect.anchoredPosition = Position(placed.Cell);
            tile.Rect.localScale = Vector3.one;
            Apply(tile, placed.Block);
            tile.Rect.SetParent(tileLayer, false);
            tiles.Add(placed.Block.Id, tile);
            return tile;
        }

        private void Apply(Tile tile, Block block)
        {
            if (ReferenceEquals(tile.Block, block)) return;
            tile.Block = block;
            bool normal = block.Kind == BlockKind.Normal;
            tile.Number.enabled = normal;
            tile.Cue.enabled = normal;
            if (normal)
            {
                tile.Face.sprite = theme.Tile(block.ColorId);
                tile.Number.text = block.Number == 1 ? "1" : "2";
                tile.Number.color = theme.NumberInk(block.ColorId);
                tile.Cue.sprite = theme.Get("cue-" + block.ColorId);
                tile.Cue.color = theme.CueInk(block.ColorId);
            }
            else
            {
                tile.Face.sprite = theme.Get(block.Damage == 0 ? "red" : "red-crack");
            }
        }

        public void Sync(BoardState board)
        {
            StopAllCoroutines();
            Busy = false;
            interrupted = false;
            committed = board;
            impacts.ClearBursts();
            pulsing.Clear();
            ApplyBoard(board, true);
        }

        private void ApplyBoard(BoardState board, bool resetEffects)
        {
            occupied.Clear();
            foreach (var placed in board.Occupied()) occupied.Add(placed.Block.Id);
            removed.Clear();
            foreach (var id in tiles.Keys)
                if (!occupied.Contains(id)) removed.Add(id);
            foreach (var id in removed) Remove(id);
            foreach (var placed in board.Occupied())
            {
                if (!tiles.TryGetValue(placed.Block.Id, out var tile)) tile = Show(placed);
                Apply(tile, placed.Block);
                tile.Rect.anchoredPosition = Position(placed.Cell);
                if (resetEffects)
                {
                    tile.Rect.localScale = Vector3.one;
                    tile.PulseStart = -1f;
                }
            }
        }

        private void Remove(int id)
        {
            if (!tiles.TryGetValue(id, out var tile)) return;
            tiles.Remove(id);
            pulsing.Remove(tile);
            tile.PulseStart = -1f;
            tile.Rect.SetParent(spareLayer, false);
            spareTiles.Push(tile);
        }

        public void Play(SessionTurn turn, bool reduced, Action finished)
        {
            if (Busy) Sync(committed);
            committed = turn.Board;
            if (reduced || !isActiveAndEnabled)
            {
                Sync(committed);
                finished?.Invoke();
                return;
            }

            Busy = true;
            StartCoroutine(Animate(turn, finished));
        }

        private void OnDisable()
        {
            // Pulses can still be visible after the motion has released input.
            interrupted = committed != null;
            StopAllCoroutines();
            Busy = false;
        }

        private void OnEnable()
        {
            if (interrupted) Sync(committed);
        }
    }
}

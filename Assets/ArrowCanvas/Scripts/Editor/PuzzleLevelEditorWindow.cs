using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ArrowCanvas.Content;
using ArrowCanvas.Gameplay;
using ArrowCanvas.Puzzle;
using UnityEditor;
using UnityEngine;

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// ArrowCanvas > Level Editor. Author, generate, validate and preview puzzles.
    /// Draw: drag across empty cells to create an arrow (head = last cell). Select: click an arrow, drag its head or
    /// tail cell to extend / retract it. Erase: click to delete. Mask: paint silhouette cells.
    /// </summary>
    public sealed class PuzzleLevelEditorWindow : EditorWindow
    {
        private enum Tool { Select, Draw, Erase, Mask }
        private enum Heatmap { None, Occupancy, RemovalLayer }

        private sealed class EditArrow
        {
            public List<Vector2Int> Cells = new List<Vector2Int>();
            public int Theme;
        }

        private static readonly Color[] Palette =
        {
            new Color32(0x26, 0xD9, 0xE7, 255), new Color32(0x79, 0x68, 0xFF, 255), new Color32(0xFF, 0xC8, 0x57, 255),
            new Color32(0x34, 0xD3, 0x99, 255), new Color32(0xFB, 0x71, 0x85, 255)
        };

        private int _width = 9, _height = 11;
        private readonly List<EditArrow> _arrows = new List<EditArrow>();
        private bool[] _mask;
        private string _pictureId = string.Empty;
        private int _levelNumber;
        private DifficultyTier _tier = DifficultyTier.Beginner;
        private int _chapter = -1;
        private string _tutorialKey = string.Empty;
        private string _filePath;

        private Tool _tool = Tool.Draw;
        private Heatmap _heatmap = Heatmap.RemovalLayer;
        private bool _showBlocking = true, _showRays, _rounded = true;
        private int _selected = -1;
        private EditArrow _drawing;
        private int _dragEnd; // 0 none, 1 head, -1 tail
        private bool _maskPaintValue;

        private string _seedText = "12345";
        private DifficultyTier _genTier = DifficultyTier.Intermediate;
        private int _campaignToLoad = 1;
        private int _pictureChoice;
        private PictureCatalogData _catalog;

        private string _status = "Ready.";
        private string _analysis = string.Empty;
        private int[] _layers = Array.Empty<int>();
        private int[] _firstBlocker = Array.Empty<int>();
        private List<int> _solution = new List<int>();
        private int _previewStep = -1;
        private Vector2 _leftScroll;
        private Rect _gridRect;
        private float _cell;

        [MenuItem("ArrowCanvas/Level Editor", priority = 10)]
        public static void Open() => GetWindow<PuzzleLevelEditorWindow>("ArrowCanvas Level Editor").minSize = new Vector2(900, 600);

        private void OnEnable()
        {
            _catalog = SilhouetteImporter.LoadCatalogFromDisk();
            Analyze();
        }

        // ------------------------------------------------------------------ GUI

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal();
            DrawSidebar();
            DrawCanvas();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawSidebar()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(320));
            _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll);

            EditorGUILayout.LabelField("Board", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            int w = EditorGUILayout.IntField("Width", _width);
            int h = EditorGUILayout.IntField("Height", _height);
            EditorGUILayout.EndHorizontal();
            if (w != _width || h != _height) Resize(Mathf.Clamp(w, 3, 32), Mathf.Clamp(h, 3, 32));
            if (GUILayout.Button("New empty board")) NewBoard();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Tools", EditorStyles.boldLabel);
            _tool = (Tool)GUILayout.Toolbar((int)_tool, new[] { "Select", "Draw", "Erase", "Mask" });
            _heatmap = (Heatmap)EditorGUILayout.EnumPopup("Heatmap", _heatmap);
            _showBlocking = EditorGUILayout.Toggle("Show blocking links", _showBlocking);
            _showRays = EditorGUILayout.Toggle("Show exit rays", _showRays);
            _rounded = EditorGUILayout.Toggle("Rounded preview", _rounded);

            if (_selected >= 0 && _selected < _arrows.Count)
            {
                EditorGUILayout.Space();
                var a = _arrows[_selected];
                EditorGUILayout.LabelField($"Selected arrow #{_selected + 1}", EditorStyles.boldLabel);
                EditorGUILayout.LabelField($"Length {a.Cells.Count}, head {HeadDirection(a)}, layer {(_selected < _layers.Length ? _layers[_selected] : -1)}");
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Flip head")) { a.Cells.Reverse(); Analyze(); }
                if (GUILayout.Button("Colour")) { a.Theme = (a.Theme + 1) % Palette.Length; Repaint(); }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Trim head") && a.Cells.Count > 2) { a.Cells.RemoveAt(a.Cells.Count - 1); Analyze(); }
                if (GUILayout.Button("Trim tail") && a.Cells.Count > 2) { a.Cells.RemoveAt(0); Analyze(); }
                if (GUILayout.Button("Delete")) { _arrows.RemoveAt(_selected); _selected = -1; Analyze(); }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Metadata", EditorStyles.boldLabel);
            _levelNumber = EditorGUILayout.IntField("Level number", _levelNumber);
            _tier = (DifficultyTier)EditorGUILayout.EnumPopup("Tier", _tier);
            _chapter = EditorGUILayout.IntField("Chapter index", _chapter);
            _tutorialKey = EditorGUILayout.TextField("Tutorial key", _tutorialKey);
            EditorGUILayout.LabelField("Picture id", string.IsNullOrEmpty(_pictureId) ? "(none)" : _pictureId);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Silhouette", EditorStyles.boldLabel);
            if (_catalog != null && _catalog.pictures.Length > 0)
            {
                var names = new string[_catalog.pictures.Length];
                for (int i = 0; i < names.Length; i++) names[i] = _catalog.pictures[i].id;
                _pictureChoice = EditorGUILayout.Popup("Catalog picture", Mathf.Clamp(_pictureChoice, 0, names.Length - 1), names);
                if (GUILayout.Button("Apply catalog mask to board")) ApplyCatalogMask(_catalog.pictures[_pictureChoice]);
            }
            if (GUILayout.Button("Import mask from PNG...")) ImportPngMask();
            if (GUILayout.Button("Clear mask")) { _mask = null; _pictureId = string.Empty; Analyze(); }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Generate", EditorStyles.boldLabel);
            _seedText = EditorGUILayout.TextField("Seed", _seedText);
            _genTier = (DifficultyTier)EditorGUILayout.EnumPopup("Tier preset", _genTier);
            if (GUILayout.Button("Generate from seed (keeps size + mask)")) GenerateFromSeed();
            EditorGUILayout.BeginHorizontal();
            _campaignToLoad = EditorGUILayout.IntField("Campaign level", _campaignToLoad);
            if (GUILayout.Button("Build slot", GUILayout.Width(80))) BuildCampaignSlot(_campaignToLoad);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Analyse", EditorStyles.boldLabel);
            if (GUILayout.Button("Validate + solve + difficulty")) { Analyze(); _status = _analysis; }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("<")) StepPreview(-1);
            if (GUILayout.Button(_previewStep < 0 ? "Preview solution" : $"Step {_previewStep}/{_solution.Count}")) StepPreview(_previewStep < 0 ? 1 : 0);
            if (GUILayout.Button(">")) StepPreview(1);
            if (GUILayout.Button("Reset")) { _previewStep = -1; Repaint(); }
            EditorGUILayout.EndHorizontal();
            if (GUILayout.Button("Bulk validate campaign")) ContentValidationReport.RunMenu();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("File", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Load campaign level")) LoadCampaign(_campaignToLoad);
            if (GUILayout.Button("Load JSON...")) LoadFile();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            GUI.enabled = !string.IsNullOrEmpty(_filePath);
            if (GUILayout.Button("Save")) Save(_filePath);
            GUI.enabled = true;
            if (GUILayout.Button("Save as...")) SaveAs();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField(string.IsNullOrEmpty(_filePath) ? "(unsaved)" : _filePath, EditorStyles.miniLabel);

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(_analysis, MessageType.None);
            EditorGUILayout.HelpBox(_status, MessageType.Info);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawCanvas()
        {
            var area = GUILayoutUtility.GetRect(10, 10, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(area, new Color(0.043f, 0.063f, 0.125f));
            _cell = Mathf.Floor(Mathf.Min((area.width - 20) / _width, (area.height - 20) / _height));
            _cell = Mathf.Max(8f, _cell);
            float gw = _cell * _width, gh = _cell * _height;
            _gridRect = new Rect(area.x + (area.width - gw) * 0.5f, area.y + (area.height - gh) * 0.5f, gw, gh);
            HandleInput(area);
            if (Event.current.type != EventType.Repaint) return;

            var removedInPreview = new HashSet<int>();
            if (_previewStep > 0) for (int i = 0; i < _previewStep && i < _solution.Count; i++) removedInPreview.Add(_solution[i]);
            int maxLayer = 1;
            foreach (var l in _layers) if (l > maxLayer) maxLayer = l;

            for (int y = 0; y < _height; y++)
                for (int x = 0; x < _width; x++)
                {
                    var r = CellRect(x, y);
                    var c = new Color(0.09f, 0.11f, 0.2f);
                    if (_mask != null && _mask[y * _width + x]) c = new Color(0.16f, 0.22f, 0.36f);
                    int occ = Occupant(x, y);
                    if (occ >= 0 && _heatmap == Heatmap.Occupancy) c = Color.Lerp(c, new Color(0.2f, 0.5f, 0.6f), 0.5f);
                    if (occ >= 0 && _heatmap == Heatmap.RemovalLayer && occ < _layers.Length)
                        c = _layers[occ] < 0 ? new Color(0.5f, 0.1f, 0.15f) : Color.Lerp(new Color(0.1f, 0.35f, 0.2f), new Color(0.45f, 0.15f, 0.45f), _layers[occ] / (float)maxLayer);
                    EditorGUI.DrawRect(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), c);
                }

            for (int i = 0; i < _arrows.Count; i++)
            {
                if (removedInPreview.Contains(i)) continue;
                DrawArrow(_arrows[i], i == _selected ? Color.white : Palette[_arrows[i].Theme % Palette.Length], i == _selected);
            }
            if (_drawing != null) DrawArrow(_drawing, new Color(1, 1, 1, 0.7f), false);

            if (_showBlocking)
                for (int i = 0; i < _arrows.Count && i < _firstBlocker.Length; i++)
                {
                    if (_firstBlocker[i] < 0 || removedInPreview.Contains(i)) continue;
                    var from = CellCenter(_arrows[i].Cells[_arrows[i].Cells.Count - 1]);
                    var target = _arrows[_firstBlocker[i]];
                    var to = CellCenter(NearestCell(target, _arrows[i]));
                    Handles.color = new Color(1f, 0.45f, 0.5f, 0.8f);
                    Handles.DrawDottedLine(from, to, 3f);
                }
            if (_showRays || _selected >= 0)
                for (int i = 0; i < _arrows.Count; i++)
                {
                    if (!_showRays && i != _selected) continue;
                    var a = _arrows[i];
                    if (a.Cells.Count < 2) continue;
                    var dir = a.Cells[a.Cells.Count - 1] - a.Cells[a.Cells.Count - 2];
                    var p = a.Cells[a.Cells.Count - 1] + dir;
                    while (p.x >= 0 && p.y >= 0 && p.x < _width && p.y < _height)
                    {
                        var r = CellRect(p.x, p.y);
                        EditorGUI.DrawRect(new Rect(r.center.x - 3, r.center.y - 3, 6, 6), new Color(1f, 1f, 1f, 0.5f));
                        p += dir;
                    }
                }
            if (_previewStep > 0 && _previewStep <= _solution.Count)
            {
                var a = _arrows[_solution[_previewStep - 1]];
                EditorGUI.DrawRect(CellRect(a.Cells[a.Cells.Count - 1].x, a.Cells[a.Cells.Count - 1].y), new Color(1f, 0.8f, 0.3f, 0.35f));
            }
        }

        private void DrawArrow(EditArrow a, Color color, bool selected)
        {
            if (a.Cells.Count == 0) return;
            var pts = new List<Vector3>();
            if (_rounded && a.Cells.Count >= 2)
            {
                var corners = new List<Vector2>();
                foreach (var c in a.Cells) corners.Add(CellCenter(c));
                var path = new SampledPath();
                path.Build(corners, _cell * 0.42f);
                foreach (var p in path.Points) pts.Add(p);
            }
            else foreach (var c in a.Cells) pts.Add(CellCenter(c));

            Handles.color = color;
            float width = _cell * (selected ? 0.5f : 0.4f);
            if (pts.Count >= 2) Handles.DrawAAPolyLine(width, pts.ToArray());
            else Handles.DrawSolidDisc(pts[0], Vector3.forward, width * 0.5f);
            if (a.Cells.Count >= 2)
            {
                Vector2 head = CellCenter(a.Cells[a.Cells.Count - 1]);
                Vector2 prev = CellCenter(a.Cells[a.Cells.Count - 2]);
                var dir = (head - prev).normalized;
                var n = new Vector2(-dir.y, dir.x);
                var tip = head + dir * _cell * 0.45f;
                var b = head - dir * _cell * 0.05f;
                Handles.DrawAAConvexPolygon(tip, b + n * _cell * 0.36f, b - n * _cell * 0.36f);
            }
        }

        // ------------------------------------------------------------------ input

        private void HandleInput(Rect area)
        {
            var e = Event.current;
            if (!area.Contains(e.mousePosition) && e.type != EventType.MouseUp) return;
            var cell = MouseCell(e.mousePosition);
            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0:
                    OnMouseDown(cell);
                    e.Use();
                    break;
                case EventType.MouseDrag when e.button == 0:
                    OnMouseDrag(cell);
                    e.Use();
                    break;
                case EventType.MouseUp when e.button == 0:
                    OnMouseUp();
                    e.Use();
                    break;
            }
        }

        private void OnMouseDown(Vector2Int cell)
        {
            if (!InBounds(cell)) return;
            int occ = Occupant(cell.x, cell.y);
            switch (_tool)
            {
                case Tool.Draw:
                    if (occ >= 0) { _selected = occ; break; }
                    _drawing = new EditArrow { Theme = _arrows.Count % Palette.Length };
                    _drawing.Cells.Add(cell);
                    break;
                case Tool.Erase:
                    if (occ >= 0) { _arrows.RemoveAt(occ); _selected = -1; Analyze(); }
                    break;
                case Tool.Mask:
                    _mask ??= new bool[_width * _height];
                    _maskPaintValue = !_mask[cell.y * _width + cell.x];
                    _mask[cell.y * _width + cell.x] = _maskPaintValue;
                    break;
                default:
                    _dragEnd = 0;
                    if (occ >= 0)
                    {
                        _selected = occ;
                        var a = _arrows[occ];
                        if (a.Cells[a.Cells.Count - 1] == cell) _dragEnd = 1;
                        else if (a.Cells[0] == cell) _dragEnd = -1;
                    }
                    else _selected = -1;
                    break;
            }
            Repaint();
        }

        private void OnMouseDrag(Vector2Int cell)
        {
            if (!InBounds(cell)) return;
            if (_tool == Tool.Draw && _drawing != null)
            {
                Extend(_drawing, cell, true);
            }
            else if (_tool == Tool.Mask && _mask != null)
            {
                _mask[cell.y * _width + cell.x] = _maskPaintValue;
            }
            else if (_tool == Tool.Select && _selected >= 0 && _dragEnd != 0)
            {
                if (Extend(_arrows[_selected], cell, _dragEnd > 0)) Analyze();
            }
            Repaint();
        }

        /// <summary>Extends (or retracts when moving back) an arrow end by one orthogonal cell.</summary>
        private bool Extend(EditArrow a, Vector2Int cell, bool atHead)
        {
            var end = atHead ? a.Cells[a.Cells.Count - 1] : a.Cells[0];
            if (cell == end) return false;
            var before = a.Cells.Count >= 2 ? (atHead ? a.Cells[a.Cells.Count - 2] : a.Cells[1]) : new Vector2Int(-99, -99);
            if (cell == before && a.Cells.Count > (a == _drawing ? 1 : 2))
            {
                if (atHead) a.Cells.RemoveAt(a.Cells.Count - 1);
                else a.Cells.RemoveAt(0);
                return true;
            }
            if (Mathf.Abs(cell.x - end.x) + Mathf.Abs(cell.y - end.y) != 1) return false;
            if (a.Cells.Contains(cell) || Occupant(cell.x, cell.y) >= 0) return false;
            if (atHead) a.Cells.Add(cell);
            else a.Cells.Insert(0, cell);
            return true;
        }

        private void OnMouseUp()
        {
            if (_tool == Tool.Draw && _drawing != null)
            {
                if (_drawing.Cells.Count >= 2)
                {
                    _arrows.Add(_drawing);
                    _selected = _arrows.Count - 1;
                }
                _drawing = null;
                Analyze();
            }
            if (_tool == Tool.Mask) Analyze();
            _dragEnd = 0;
            Repaint();
        }

        // ------------------------------------------------------------------ geometry helpers

        private Rect CellRect(int x, int y) => new Rect(_gridRect.x + x * _cell, _gridRect.y + (_height - 1 - y) * _cell, _cell, _cell);
        private Vector2 CellCenter(Vector2Int c) => CellRect(c.x, c.y).center;
        private bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < _width && c.y < _height;

        private Vector2Int MouseCell(Vector2 mouse)
        {
            int x = Mathf.FloorToInt((mouse.x - _gridRect.x) / _cell);
            int yFromTop = Mathf.FloorToInt((mouse.y - _gridRect.y) / _cell);
            return new Vector2Int(x, _height - 1 - yFromTop);
        }

        private int Occupant(int x, int y)
        {
            for (int i = 0; i < _arrows.Count; i++)
                foreach (var c in _arrows[i].Cells)
                    if (c.x == x && c.y == y) return i;
            return -1;
        }

        private static Vector2Int NearestCell(EditArrow target, EditArrow from)
        {
            var head = from.Cells[from.Cells.Count - 1];
            var dir = head - from.Cells[from.Cells.Count - 2];
            var p = head + dir;
            for (int i = 0; i < 64; i++, p += dir)
                if (target.Cells.Contains(p)) return p;
            return target.Cells[0];
        }

        private static Direction HeadDirection(EditArrow a)
        {
            if (a.Cells.Count < 2) return Direction.Up;
            var d = a.Cells[a.Cells.Count - 1] - a.Cells[a.Cells.Count - 2];
            return Directions.TryFromDelta(d.x, d.y, out var dir) ? dir : Direction.Up;
        }

        // ------------------------------------------------------------------ data conversion

        private LevelData ToLevel()
        {
            var level = new LevelData
            {
                generatorVersion = LevelGenerator.Version,
                id = _levelNumber > 0 ? CampaignPlan.LevelId(_levelNumber) : "custom",
                mode = (int)LevelMode.Campaign,
                levelNumber = _levelNumber,
                tier = (int)_tier,
                chapterIndex = _chapter,
                width = _width,
                height = _height,
                pictureId = _pictureId ?? string.Empty,
                pictureMask = _mask != null ? LevelGenerator.MaskToString(_mask) : string.Empty,
                tutorialKey = _tutorialKey ?? string.Empty,
                arrows = new ArrowData[_arrows.Count]
            };
            for (int i = 0; i < _arrows.Count; i++)
            {
                var a = _arrows[i];
                var flat = new int[a.Cells.Count * 2];
                for (int c = 0; c < a.Cells.Count; c++)
                {
                    flat[c * 2] = a.Cells[c].x;
                    flat[c * 2 + 1] = a.Cells[c].y;
                }
                level.arrows[i] = new ArrowData { id = i + 1, path = flat, head = (int)HeadDirection(a), theme = a.Theme };
            }
            return level;
        }

        private void FromLevel(LevelData level)
        {
            _width = level.width;
            _height = level.height;
            _levelNumber = level.levelNumber;
            _tier = level.Tier;
            _chapter = level.chapterIndex;
            _pictureId = level.pictureId ?? string.Empty;
            _tutorialKey = level.tutorialKey ?? string.Empty;
            _mask = null;
            if (!string.IsNullOrEmpty(level.pictureMask))
            {
                _mask = new bool[_width * _height];
                for (int i = 0; i < _mask.Length && i < level.pictureMask.Length; i++) _mask[i] = level.pictureMask[i] == '1';
            }
            _arrows.Clear();
            foreach (var a in level.arrows)
            {
                var ea = new EditArrow { Theme = a.theme };
                for (int i = 0; i + 1 < a.path.Length; i += 2) ea.Cells.Add(new Vector2Int(a.path[i], a.path[i + 1]));
                _arrows.Add(ea);
            }
            _selected = -1;
            _previewStep = -1;
            Analyze();
        }

        // ------------------------------------------------------------------ commands

        private void NewBoard()
        {
            _arrows.Clear();
            _mask = null;
            _pictureId = string.Empty;
            _filePath = null;
            _selected = -1;
            Analyze();
        }

        private void Resize(int w, int h)
        {
            _width = w;
            _height = h;
            _arrows.RemoveAll(a => a.Cells.Exists(c => c.x >= w || c.y >= h));
            _mask = null;
            Analyze();
        }

        private void ApplyCatalogMask(PictureDefinition def)
        {
            _mask = PictureMasks.Fit(def.mask, def.maskSize, _width, _height, _width >= 14 ? 1 : 0);
            _pictureId = def.id;
            _status = $"Mask '{def.id}' applied: {PictureMasks.Count(_mask)} cells.";
            Analyze();
        }

        private void ImportPngMask()
        {
            string path = EditorUtility.OpenFilePanel("Silhouette PNG", "Assets", "png");
            if (string.IsNullOrEmpty(path)) return;
            string m = SilhouetteImporter.ReadMask(path, SilhouetteImporter.MaskSize);
            if (m == null) { _status = "Could not read PNG."; return; }
            _mask = PictureMasks.Fit(m, SilhouetteImporter.MaskSize, _width, _height, _width >= 14 ? 1 : 0);
            _pictureId = Path.GetFileNameWithoutExtension(path);
            _status = $"Imported mask from {path} ({PictureMasks.Count(_mask)} cells). Not every image packs well - review and edit.";
            Analyze();
        }

        private void GenerateFromSeed()
        {
            if (!ulong.TryParse(_seedText, out ulong seed)) seed = Common.Fnv1a.Hash64(_seedText);
            var settings = DailyChallenge.SettingsFor(_genTier == DifficultyTier.SpecialPicture ? DifficultyTier.Expert : _genTier);
            settings.Width = _width;
            settings.Height = _height;
            settings.Mask = _mask;
            settings.FillHolesWithTailExtension = _mask != null;
            if (_mask != null) settings.TargetFillPercent = 97;
            var result = LevelGenerator.Generate(settings, seed);
            if (result.Arrows.Count == 0) { _status = "Generation failed: " + result.Diagnostics; return; }
            var level = LevelGenerator.ToLevelData(result, settings, "custom", LevelMode.Campaign, _levelNumber, _genTier, _chapter, unchecked((long)seed), _pictureId);
            FromLevel(level);
            _status = $"Generated seed {seed}: success={result.Success} fill={result.FillPercent}% ({result.Diagnostics})";
        }

        private void BuildCampaignSlot(int n)
        {
            if (n < 1 || n > CampaignPlan.TotalLevels) return;
            _catalog ??= SilhouetteImporter.LoadCatalogFromDisk();
            var log = new StringBuilder();
            FromLevel(CampaignBuilder.Build(n, _catalog, log));
            _status = log.ToString();
        }

        private void LoadCampaign(int n)
        {
            string path = $"{BulkLevelGenerator.CampaignFolder}/level_{n:000}.json";
            if (!File.Exists(path)) { _status = "Missing " + path; return; }
            FromLevel(JsonUtility.FromJson<LevelData>(File.ReadAllText(path)));
            _filePath = path;
            _status = "Loaded " + path;
        }

        private void LoadFile()
        {
            string path = EditorUtility.OpenFilePanel("Level JSON", "Assets/ArrowCanvas/Resources/Levels", "json");
            if (string.IsNullOrEmpty(path)) return;
            FromLevel(JsonUtility.FromJson<LevelData>(File.ReadAllText(path)));
            _filePath = path;
            _status = "Loaded " + path;
        }

        private void SaveAs()
        {
            string path = EditorUtility.SaveFilePanel("Save level", "Assets/ArrowCanvas/Resources/Levels", "level.json", "json");
            if (!string.IsNullOrEmpty(path)) Save(path);
        }

        private void Save(string path)
        {
            var level = ToLevel();
            var report = LevelValidator.Validate(level);
            if (!report.IsValid && !EditorUtility.DisplayDialog("Invalid level", report.ToString() + "\n\nSave anyway?", "Save", "Cancel")) return;
            if (report.IsValid)
            {
                var board = LevelConversion.CreateBoard(level);
                level.difficulty = DifficultyEvaluator.Evaluate(board, _mask != null ? PictureMasks.Count(_mask) : -1);
                level.verifiedSolution = report.Solve.SolutionIds;
            }
            level.checksum = LevelChecksum.Compute(level);
            File.WriteAllText(path, JsonUtility.ToJson(level, false));
            _filePath = path;
            AssetDatabase.Refresh();
            _status = $"Saved {path} ({report})";
        }

        private void StepPreview(int delta)
        {
            if (_solution.Count == 0) { _status = "No solution to preview (board unsolvable or empty)."; return; }
            _previewStep = Mathf.Clamp((_previewStep < 0 ? 0 : _previewStep) + delta, 0, _solution.Count);
            Repaint();
        }

        /// <summary>Validates, solves, scores and computes per-arrow removal layers and first blockers.</summary>
        private void Analyze()
        {
            _solution.Clear();
            _previewStep = -1;
            _layers = new int[_arrows.Count];
            _firstBlocker = new int[_arrows.Count];
            for (int i = 0; i < _arrows.Count; i++) { _layers[i] = -1; _firstBlocker[i] = -1; }
            var level = ToLevel();
            var report = LevelValidator.Validate(level, false);
            if (!report.IsValid)
            {
                _analysis = "Invalid:\n- " + string.Join("\n- ", report.Errors);
                Repaint();
                return;
            }
            var board = LevelConversion.CreateBoard(level);
            for (int i = 0; i < board.ArrowCount; i++)
            {
                var r = board.Evaluate(i);
                _firstBlocker[i] = r.Reason == MoveBlockReason.Arrow ? r.BlockerIndex : -1;
            }
            // Peel layers: everything free now is layer 0, then remove them all, and so on.
            var sim = board.Clone();
            var free = new List<int>();
            int layer = 0;
            while (true)
            {
                PuzzleSolver.GetRemovable(sim, free);
                if (free.Count == 0) break;
                foreach (int i in free) { _layers[i] = layer; sim.ForceRemove(i); }
                layer++;
            }
            var solve = PuzzleSolver.Solve(board);
            foreach (var id in solve.SolutionIds) _solution.Add(board.IndexOfId(id));
            var diff = DifficultyEvaluator.Evaluate(board, _mask != null ? PictureMasks.Count(_mask) : -1);
            int coverage = _mask != null ? CoverageNow() : -1;
            _analysis = $"{(solve.Solvable ? "SOLVABLE" : $"UNSOLVABLE ({solve.DeadlockedIndices.Length} deadlocked, shown red)")}\n" +
                        $"Arrows {diff.arrowCount}, fill {diff.occupancyPercent}%, avg len {diff.averageLengthX100 / 100f:0.0}, turns {diff.averageTurnsX100 / 100f:0.0}\n" +
                        $"Initially free {diff.initiallyFree}, edges {diff.dependencyEdges}, longest chain {diff.longestChain}, layers {layer}\n" +
                        $"Score {diff.score}{(coverage >= 0 ? $", silhouette coverage {coverage}%" : "")}" +
                        (report.Warnings.Count > 0 ? "\nWarnings: " + string.Join("; ", report.Warnings.GetRange(0, Math.Min(3, report.Warnings.Count))) : "");
            Repaint();
        }

        private int CoverageNow()
        {
            var occupied = new bool[_width * _height];
            foreach (var a in _arrows) foreach (var c in a.Cells) occupied[c.y * _width + c.x] = true;
            return PictureMasks.CoveragePercent(_mask, occupied);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace GeneLedger
{
    // ─── Data types ───────────────────────────────────────────────────────────

    public enum PawnOrigin { Colonist, Slave, Prisoner, Corpse, Genepack, Enemy }

    public enum SortMode
    {
        Alphabetical,
        ComplexityHigh,
        MetabolismHigh,
        MetabolismLow,
        ArchiteCost
    }

    public enum GroupMode { ByCategory, ByOrigin }

    public class GeneCarrier
    {
        public string Label;
        public PawnOrigin Origin;
        public Thing Thing;
        public bool IsFrozen;
        public bool IsRotting;
    }

    public class GeneEntry
    {
        public GeneDef Def;
        public List<GeneCarrier> Carriers = new List<GeneCarrier>();
        public int Count { get { return Carriers.Count; } }

        public bool HasFreeColonist => Carriers.Any(c => c.Origin == PawnOrigin.Colonist);
        public bool HasSlave => Carriers.Any(c => c.Origin == PawnOrigin.Slave);
        public bool HasPrisoner => Carriers.Any(c => c.Origin == PawnOrigin.Prisoner);
        public bool HasCorpse => Carriers.Any(c => c.Origin == PawnOrigin.Corpse);
        public bool HasGenepack => Carriers.Any(c => c.Origin == PawnOrigin.Genepack);
        public bool HasEnemy => Carriers.Any(c => c.Origin == PawnOrigin.Enemy);

        public bool HasPrisonerOrSlave => HasSlave || HasPrisoner;
    }

    // ─── Main window ──────────────────────────────────────────────────────────

    public class MainTabWindow_GeneLedger : MainTabWindow
    {
        private const float GeneSize = 90f;
        private const float GeneGap = 12f;

        private const float TopBarH = 35f;
        private const float CtrlBarH = 30f;
        private const float CtrlPad = 8f;
        private const float HeaderH = 26f;
        private const float RowPad = 14f;

        // ── Search & sort state ──────────────────────────────────────────────
        private string _searchText = string.Empty;
        private SortMode _sortMode = SortMode.Alphabetical;
        private GroupMode _groupMode = GroupMode.ByCategory;
        private Vector2 _scrollPos;

        // ── Gene source toggles ───────────────────────────────────────────────
        private static bool _showColonists = true;
        private static bool _showSlaves = true;
        private static bool _showPrisoners = true;
        private static bool _showCorpses = true;
        private static bool _showGenepacks = true;
        private static bool _showEnemies = false;

        // ── Gene cache ───────────────────────────────────────────────────────
        private List<GeneEntry> _cached = new List<GeneEntry>();
        private int _lastCacheTick = -999;
        private const int CacheInterval = 900;

        // ── Progressive rendering ─────────────────────────────────────────────
        private const int MaxCardsPerFrame = 120;

        // ── Border colours ───────────────────────────────────────────────────
        private static readonly Color ColonistBorder = new Color(0.2f, 0.65f, 1.0f);
        private static readonly Color PrisonerSlaveBorder = new Color(1.0f, 0.8f, 0.15f);
        private static readonly Color CorpseBorder = new Color(0.55f, 0.55f, 0.55f);
        private static readonly Color GenepackBorder = new Color(0.7f, 0.35f, 1.0f);
        private static readonly Color EnemyBorder = new Color(1.0f, 0.25f, 0.25f);

        // ── Dynamic search suggestions ────────────────────────────────────────
        private static readonly string[] SuggestionPrefixes =
        {
            "category:", "mod:", "xeno:", "c:", "m:", "a:"
        };
        private static readonly string[] SuggestionDescriptions =
        {
            "Filter by gene category",
            "Filter by mod name",
            "Filter by xenotype name",
            "Filter by Complexity (e.g. c:<=3)",
            "Filter by Metabolism (e.g. m:>0)",
            "Filter by Archite cost (e.g. a:1)"
        };

        public override Vector2 RequestedTabSize { get { return new Vector2(1010f, 684f); } }

        // ─────────────────────────────────────────────────────────────────────
        //  Main draw
        // ─────────────────────────────────────────────────────────────────────

        public override void DoWindowContents(Rect inRect)
        {
            RefreshCacheIfNeeded();

            float y = 0f;

            // Header line: Title + Info + Legend
            DrawHeader(new Rect(0f, y, inRect.width, TopBarH));
            y += TopBarH + 2f;

            // Controls line: Search + Buttons
            DrawControlBar(new Rect(0f, y, inRect.width, CtrlBarH));
            y += CtrlBarH + 6f;

            // Gene grid
            DrawGeneGrid(new Rect(0f, y, inRect.width, inRect.height - y));

            // Search suggestions overlay (drawn on top)
            DrawSearchSuggestions(new Rect(0f, TopBarH + 2f, inRect.width, CtrlBarH));
        }

        private void DrawHeader(Rect r)
        {
            // Title
            Text.Font = GameFont.Medium;
            float titleW = Text.CalcSize("Gene Ledger").x;
            Widgets.Label(new Rect(0f, r.y, titleW, r.height), "Gene Ledger");
            Text.Font = GameFont.Small;

            // Info button
            float infoSize = 24f;
            float infoX = titleW + 15f;
            float infoY = r.y + (r.height - infoSize) / 2f;
            Rect infoRect = new Rect(infoX, infoY, infoSize, infoSize);

            Texture2D infoTex = ContentFinder<Texture2D>.Get("UI/Buttons/InfoButton");
            Widgets.ButtonImage(infoRect, infoTex);
            TooltipHandler.TipRegion(infoRect, GetSearchHelp());

            // Legend
            DrawLegend(new Rect(infoRect.xMax + 15f, r.y, r.width - infoRect.xMax - 15f, r.height));
        }

        private void DrawControlBar(Rect bar)
        {
            float refreshW = 100f;
            float groupW = 140f;
            float sortW = 200f;
            float searchW = bar.width - refreshW - sortW - groupW - CtrlPad * 3;

            float x = 0f;

            // ── Search field ─────────────────────────────────────────────────
            Rect searchRect = new Rect(x, bar.y, searchW, bar.height);

            if (Event.current.type == EventType.MouseDown
                && Event.current.button == 1
                && searchRect.Contains(Event.current.mousePosition))
            {
                _searchText = string.Empty;
                SoundDefOf.Tick_Low.PlayOneShotOnCamera();
                Event.current.Use();
            }

            string prev = _searchText;
            _searchText = Widgets.TextField(searchRect, _searchText);

            if (_searchText.NullOrEmpty())
            {
                GUI.color = new Color(0.5f, 0.5f, 0.5f, 0.7f);
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(searchRect.ContractedBy(8f, 0f), "Search genes... (Right-click to clear)");
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;
            }

            x += searchW + CtrlPad;

            // ── Group toggle ──────────────────────────────────────────────────
            if (Widgets.ButtonText(new Rect(x, bar.y, groupW, bar.height),
                _groupMode == GroupMode.ByCategory ? "Group: Category" : "Group: Origin"))
            {
                _groupMode = _groupMode == GroupMode.ByCategory ? GroupMode.ByOrigin : GroupMode.ByCategory;
                SoundDefOf.Click.PlayOneShotOnCamera();
            }
            x += groupW + CtrlPad;

            // ── Sort cycle ────────────────────────────────────────────────────
            string sortLbl;
            switch (_sortMode)
            {
                case SortMode.Alphabetical: sortLbl = "Sort: Alphabetical"; break;
                case SortMode.ComplexityHigh: sortLbl = "Sort: Complexity ↓"; break;
                case SortMode.MetabolismHigh: sortLbl = "Sort: Metabolism ↓"; break;
                case SortMode.MetabolismLow: sortLbl = "Sort: Metabolism ↑"; break;
                case SortMode.ArchiteCost: sortLbl = "Sort: Archite Cost"; break;
                default: sortLbl = "Sort"; break;
            }
            if (Widgets.ButtonText(new Rect(x, bar.y, sortW, bar.height), sortLbl))
            {
                _sortMode = (SortMode)(((int)_sortMode + 1) % 5);
                SoundDefOf.Click.PlayOneShotOnCamera();
            }

            // ── Refresh ──────────────────────────────────────────────────────
            Rect refreshRect = new Rect(bar.width - refreshW, bar.y, refreshW, bar.height);
            if (Widgets.ButtonText(refreshRect, "↺ Refresh"))
            {
                _lastCacheTick = -999;
                SoundDefOf.Click.PlayOneShotOnCamera();
            }
            TooltipHandler.TipRegion(refreshRect, "Force a new scan of all pawns and corpses on the map.\n\nThe ledger automatically refreshes every 15 seconds (when the ledger is open), but you can force it if a pawn just died or arrived.");
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Dynamic search suggestions overlay
        // ─────────────────────────────────────────────────────────────────────

        private void DrawSearchSuggestions(Rect controlBarRect)
        {
            if (_searchText.NullOrEmpty()) return;

            string lastToken = GetLastToken(_searchText);
            if (lastToken.NullOrEmpty()) return;

            var matches = new List<int>();
            for (int i = 0; i < SuggestionPrefixes.Length; i++)
            {
                if (SuggestionPrefixes[i].StartsWith(lastToken, StringComparison.OrdinalIgnoreCase)
                    && !lastToken.Equals(SuggestionPrefixes[i], StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(i);
                }
            }

            if (matches.Count == 0) return;

            float panelX = controlBarRect.x;
            float panelY = controlBarRect.yMax;
            float rowH = 22f;
            float panelW = 300f;
            float panelH = matches.Count * rowH + 4f;

            Rect panelRect = new Rect(panelX, panelY, panelW, panelH);
            Widgets.DrawBoxSolid(panelRect, new Color(0.08f, 0.08f, 0.12f, 0.97f));
            DrawThinBorder(panelRect, new Color(0.3f, 0.5f, 0.9f, 0.8f));

            Text.Font = GameFont.Tiny;
            float ry = panelRect.y + 2f;
            foreach (int idx in matches)
            {
                Rect rowRect = new Rect(panelRect.x, ry, panelW, rowH);
                if (rowRect.Contains(Event.current.mousePosition))
                    Widgets.DrawBoxSolid(rowRect, new Color(0.2f, 0.35f, 0.7f, 0.55f));

                GUI.color = new Color(0.5f, 0.8f, 1f);
                Widgets.Label(new Rect(rowRect.x + 6f, ry + 2f, 60f, rowH - 4f), SuggestionPrefixes[idx]);

                GUI.color = new Color(0.7f, 0.7f, 0.7f);
                Widgets.Label(new Rect(rowRect.x + 70f, ry + 2f, panelW - 76f, rowH - 4f), SuggestionDescriptions[idx]);
                GUI.color = Color.white;

                if (Widgets.ButtonInvisible(rowRect))
                {
                    int lastSpace = _searchText.LastIndexOf(' ');
                    if (lastSpace >= 0)
                        _searchText = _searchText.Substring(0, lastSpace + 1) + SuggestionPrefixes[idx];
                    else
                        _searchText = SuggestionPrefixes[idx];

                    SoundDefOf.Tick_High.PlayOneShotOnCamera();
                }
                ry += rowH;
            }
            Text.Font = GameFont.Small;
        }

        private static string GetLastToken(string text)
        {
            if (text.NullOrEmpty()) return string.Empty;
            int lastOp = -1;
            char[] ops = { ' ', '&', '|', '!', '(' };
            lastOp = text.LastIndexOfAny(ops);
            string token = lastOp < 0 ? text : text.Substring(lastOp + 1).TrimStart();
            return (token.Length > 0 && !token.Contains(':')) ? token : string.Empty;
        }

        private static void DrawLegend(Rect r)
        {
            GameFont prev = Text.Font;
            Text.Font = GameFont.Tiny;

            float chipW = 12f;
            string s1 = "Colonist";
            string s2 = "Slave";
            string s3 = "Prisoner";
            string s4 = "Corpse";
            string s5 = "Genepack";
            string s6 = "Enemy";

            float CalcW(string s) => chipW + 4f + Text.CalcSize(s).x + 12f;
            float totalW = CalcW(s1) + CalcW(s2) + CalcW(s3) + CalcW(s4) + CalcW(s5) + CalcW(s6);
            float bx = r.xMax - totalW;

            DrawLegendChip(ref bx, r.y, r.height, ColonistBorder, s1, ref _showColonists);
            DrawLegendChip(ref bx, r.y, r.height, PrisonerSlaveBorder, s2, ref _showSlaves);
            DrawLegendChip(ref bx, r.y, r.height, PrisonerSlaveBorder, s3, ref _showPrisoners);
            DrawLegendChip(ref bx, r.y, r.height, CorpseBorder, s4, ref _showCorpses);
            DrawLegendChip(ref bx, r.y, r.height, GenepackBorder, s5, ref _showGenepacks);
            DrawLegendChip(ref bx, r.y, r.height, EnemyBorder, s6, ref _showEnemies);

            Text.Font = prev;
        }

        private static void DrawLegendChip(ref float x, float y, float h, Color c, string label, ref bool flag)
        {
            float chipW = 12f;
            float chipH = 12f;
            float cy = y + (h - chipH) / 2f + 1f;

            Vector2 lblSize = Text.CalcSize(label);
            Rect clickRect = new Rect(x, y, chipW + 6f + lblSize.x + 12f, h);

            if (Widgets.ButtonInvisible(clickRect))
            {
                flag = !flag;
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }

            if (Mouse.IsOver(clickRect))
            {
                Widgets.DrawHighlight(clickRect);
            }

            Color displayColor = flag ? c : c * 0.3f;
            Widgets.DrawBoxSolid(new Rect(x, cy, chipW, chipH), displayColor);
            x += chipW + 6f;

            GUI.color = flag ? new Color(0.85f, 0.85f, 0.85f) : new Color(0.85f, 0.85f, 0.85f, 0.4f);
            Widgets.Label(new Rect(x, y + (h - lblSize.y) / 2f, lblSize.x + 6f, lblSize.y), label);
            GUI.color = Color.white;
            x += lblSize.x + 12f;
        }

        private void DrawGeneGrid(Rect area)
        {
            // 1. Filter by search text
            var filtered = FilterEntries(_cached, _searchText);

            // 2. Filter carriers by active toggles
            var displayList = new List<GeneEntry>();
            foreach (var entry in filtered)
            {
                var visibleCarriers = entry.Carriers.Where(c =>
                    (c.Origin == PawnOrigin.Colonist && _showColonists) ||
                    (c.Origin == PawnOrigin.Slave && _showSlaves) ||
                    (c.Origin == PawnOrigin.Prisoner && _showPrisoners) ||
                    (c.Origin == PawnOrigin.Corpse && _showCorpses) ||
                    (c.Origin == PawnOrigin.Genepack && _showGenepacks) ||
                    (c.Origin == PawnOrigin.Enemy && _showEnemies)
                ).ToList();

                if (visibleCarriers.Any())
                {
                    displayList.Add(new GeneEntry { Def = entry.Def, Carriers = visibleCarriers });
                }
            }

            var sorted = SortEntries(displayList, _sortMode);

            if (sorted.Count == 0)
            {
                GUI.color = Color.gray;
                Widgets.Label(area, _searchText.NullOrEmpty()
                    ? "No genes found. Try enabling more source filters in the legend."
                    : "No genes match the current search.");
                GUI.color = Color.white;
                return;
            }

            var groups = BuildGroups(sorted, _groupMode);

            float stride = GeneSize + GeneGap;
            float viewWidth = area.width - 16f;
            int cols = Math.Max(1, Mathf.FloorToInt((viewWidth + GeneGap) / stride));
            float gridWidth = cols * GeneSize + (cols - 1) * GeneGap;
            float leftMargin = Mathf.Max(0f, (viewWidth - gridWidth) / 2f);

            float totalH = 0f;
            foreach (var pair in groups)
            {
                totalH += HeaderH + 8f;
                int rows = Mathf.CeilToInt((float)pair.Value.Count / cols);
                totalH += rows * stride - GeneGap + RowPad;
            }
            totalH += RowPad;

            var viewRect = new Rect(0f, 0f, viewWidth, totalH);
            Widgets.BeginScrollView(area, ref _scrollPos, viewRect);

            var visible = new Rect(0f, _scrollPos.y, viewWidth, area.height);

            float curY = 0f;
            int drawnCards = 0;

            foreach (var pair in groups)
            {
                string header = pair.Key;
                List<GeneEntry> entries = pair.Value;

                Rect headerRect = new Rect(0f, curY, viewWidth, HeaderH);
                if (visible.Overlaps(headerRect))
                {
                    Text.Font = GameFont.Small;
                    GUI.color = new Color(0.85f, 0.85f, 0.85f);
                    Text.Anchor = TextAnchor.LowerLeft;
                    Widgets.Label(new Rect(4f, curY, viewWidth - 8f, HeaderH - 4f), header.ToUpperInvariant());
                    Text.Anchor = TextAnchor.UpperLeft;

                    GUI.color = new Color(0.3f, 0.3f, 0.3f);
                    Widgets.DrawLineHorizontal(0f, curY + HeaderH - 2f, viewWidth);
                    GUI.color = Color.white;
                }
                curY += HeaderH + 8f;

                int col = 0;
                int row = 0;
                foreach (var entry in entries)
                {
                    if (col >= cols) { col = 0; row++; }

                    float cx = leftMargin + col * stride;
                    float cy = curY + row * stride;
                    var geneRect = new Rect(cx, cy, GeneSize, GeneSize);

                    if (visible.Overlaps(geneRect))
                    {
                        if (drawnCards < MaxCardsPerFrame)
                        {
                            DrawGeneCard(geneRect, entry);
                            drawnCards++;
                        }
                        else
                        {
                            Widgets.DrawBoxSolid(geneRect, new Color(0.15f, 0.15f, 0.15f, 0.5f));
                        }
                    }
                    col++;
                }

                int totalRows = Mathf.CeilToInt((float)entries.Count / cols);
                curY += totalRows * stride - GeneGap + RowPad;
            }

            Widgets.EndScrollView();
        }

        private static void DrawGeneCard(Rect rect, GeneEntry entry)
        {
            if (Event.current.type == EventType.MouseDown
                && Event.current.button == 1
                && rect.Contains(Event.current.mousePosition))
            {
                ShowContextMenu(entry);
                Event.current.Use();
            }

            GeneEntry cap = entry;
            Func<string> extraTip = delegate
            {
                string baseTip = BuildCarrierTooltip(cap);
                string interactionHint = "\n\n" + "Right-click for options (Apply Ability, Go To)".Colorize(ColorLibrary.Grey);
                return baseTip + interactionHint;
            };

            GeneUIUtility.DrawGeneDef(entry.Def, rect, GeneType.Xenogene, extraTip, true, true, false);
            DrawBorder(rect, GetBorderColor(entry), 2f);

            float sx = rect.x + 8f;
            float sy = rect.y + 8f;

            bool hasFrozen = entry.Carriers.Any(c => c.IsFrozen);
            bool hasRotting = entry.Carriers.Any(c => c.IsRotting);
            if (hasFrozen || hasRotting)
            {
                GameFont prevFont = Text.Font;
                Text.Font = GameFont.Tiny;
                if (hasFrozen) DrawStatusBadge("❄", ref sx, sy, new Color(0.4f, 0.8f, 1f));
                if (hasRotting) DrawStatusBadge("~", ref sx, sy, new Color(0.7f, 0.9f, 0.3f));
                Text.Font = prevFont;
            }

            if (entry.Count > 1)
            {
                GameFont prevFont = Text.Font;
                Text.Font = GameFont.Tiny;
                string badge = "×" + entry.Count;
                Vector2 sz = Text.CalcSize(badge);
                Rect badgeR = new Rect(rect.xMax - sz.x - 9f, sy, sz.x + 4f, sz.y + 2f);
                Widgets.DrawBoxSolid(badgeR, new Color(0.12f, 0.12f, 0.12f, 0.9f));
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(badgeR, badge);
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = prevFont;
            }
        }

        private static void DrawBorder(Rect rect, Color c, float thickness)
        {
            GUI.color = c;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), BaseContent.WhiteTex);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), BaseContent.WhiteTex);
            GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), BaseContent.WhiteTex);
            GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), BaseContent.WhiteTex);
            GUI.color = Color.white;
        }

        private static void DrawThinBorder(Rect rect, Color c) => DrawBorder(rect, c, 1f);

        private static void DrawStatusBadge(string text, ref float x, float y, Color bgColor)
        {
            Vector2 sz = Text.CalcSize(text);
            Rect r = new Rect(x, y, sz.x + 4f, sz.y + 2f);
            Widgets.DrawBoxSolid(r, new Color(0.15f, 0.15f, 0.15f, 0.95f));
            GUI.color = bgColor;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(r, text);
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            x += r.width + 2f;
        }

        private static Color GetBorderColor(GeneEntry entry)
        {
            if (entry.HasFreeColonist) return ColonistBorder;
            if (entry.HasSlave || entry.HasPrisoner) return PrisonerSlaveBorder;
            if (entry.HasCorpse) return CorpseBorder;
            if (entry.HasGenepack) return GenepackBorder;
            if (entry.HasEnemy) return EnemyBorder;
            return CorpseBorder;
        }

        private static void ShowContextMenu(GeneEntry entry)
        {
            var mainOptions = new List<FloatMenuOption>();

            // 1. Navigation Options
            foreach (var carrier in entry.Carriers)
            {
                GeneCarrier cap = carrier;
                string label = $"Go to {cap.Label}";
                if (cap.IsFrozen) label += " ❄";
                if (cap.IsRotting) label += " ~";

                mainOptions.Add(new FloatMenuOption(label, () =>
                {
                    if (cap.Thing != null && cap.Thing.Spawned)
                        CameraJumper.TryJumpAndSelect(cap.Thing);
                }));
            }

            // 2. Ability Sub-menu (Unified to avoid clutter)
            var controllablePawns = Find.CurrentMap.mapPawns.AllPawnsSpawned
                .Where(p => p.IsColonistPlayerControlled || p.IsSlaveOfColony)
                .OrderBy(p => p.IsSlaveOfColony)
                .ThenBy(p => p.LabelShortCap)
                .ToList();

            if (controllablePawns.Any())
            {
                mainOptions.Add(new FloatMenuOption("Apply Ability...", () =>
                {
                    var actorOptions = new List<FloatMenuOption>();
                    foreach (Pawn actor in controllablePawns)
                    {
                        Pawn localActor = actor;

                        var validAbilities = localActor.abilities?.AllAbilitiesForReading
                            .Where(a => a.CanCast.Accepted && entry.Carriers.Any(c => a.CanApplyOn((LocalTargetInfo)c.Thing) && a.verb.targetParams.CanTarget(c.Thing)))
                            .ToList();

                        if (validAbilities == null || !validAbilities.Any()) continue;

                        Color labelColor = localActor.IsSlaveOfColony ? PrisonerSlaveBorder : Color.white;
                        string coloredLabel = localActor.LabelShortCap.Colorize(labelColor);

                        actorOptions.Add(new FloatMenuOption(coloredLabel, () =>
                        {
                            var abilityOptions = new List<FloatMenuOption>();
                            foreach (var ability in validAbilities)
                            {
                                var localAbility = ability;
                                abilityOptions.Add(new FloatMenuOption(localAbility.def.LabelCap, () =>
                                {
                                    var targetOptions = new List<FloatMenuOption>();
                                    foreach (var carrier in entry.Carriers)
                                    {
                                        if (localAbility.CanApplyOn((LocalTargetInfo)carrier.Thing) && localAbility.verb.targetParams.CanTarget(carrier.Thing))
                                        {
                                            GeneCarrier localCarrier = carrier;
                                            string targetLabel = localCarrier.Label;
                                            if (localCarrier.IsFrozen) targetLabel += " ❄";
                                            if (localCarrier.IsRotting) targetLabel += " ~";

                                            targetOptions.Add(new FloatMenuOption(targetLabel, () =>
                                            {
                                                Action castAction = () =>
                                                {
                                                    if (localAbility.verb.verbProps.nonInterruptingSelfCast)
                                                    {
                                                        localAbility.verb.TryStartCastOn(localAbility.verb.Caster, false, true, false, false);
                                                    }
                                                    else
                                                    {
                                                        Job job = localAbility.GetJob(localCarrier.Thing, localCarrier.Thing);
                                                        localActor.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                                                    }
                                                };

                                                try
                                                {
                                                    Window dialog = localAbility.ConfirmationDialog((LocalTargetInfo)localCarrier.Thing, castAction);
                                                    if (dialog == null) castAction();
                                                    else Find.WindowStack.Add(dialog);
                                                }
                                                catch (Exception ex)
                                                {
                                                    Messages.Message("Failed to open ritual window. Check if a valid ritual spot or altar is available.", MessageTypeDefOf.RejectInput, false);
                                                    Log.Warning("Gene Ledger: Exception in ConfirmationDialog for " + localAbility.def.defName + ": " + ex.Message);
                                                }
                                            }));
                                        }
                                    }

                                    if (targetOptions.Count == 1)
                                        targetOptions[0].action();
                                    else if (targetOptions.Any())
                                        Find.WindowStack.Add(new FloatMenu(targetOptions));
                                }));
                            }
                            Find.WindowStack.Add(new FloatMenu(abilityOptions));
                        }));
                    }

                    if (actorOptions.Any())
                        Find.WindowStack.Add(new FloatMenu(actorOptions));
                    else
                        Messages.Message("No controlled pawns have valid abilities for these targets.", MessageTypeDefOf.RejectInput, false);
                }));
            }

            Find.WindowStack.Add(new FloatMenu(mainOptions));
        }

        private static List<KeyValuePair<string, List<GeneEntry>>> BuildGroups(List<GeneEntry> sorted, GroupMode mode)
        {
            var result = new List<KeyValuePair<string, List<GeneEntry>>>();
            if (mode == GroupMode.ByCategory)
            {
                var byCategory = sorted.GroupBy(e => e.Def.displayCategory != null ? e.Def.displayCategory.label : "Other").OrderBy(g => g.Key);
                foreach (var g in byCategory) result.Add(new KeyValuePair<string, List<GeneEntry>>(g.Key, g.ToList()));
            }
            else
            {
                var col = sorted.Where(e => e.HasFreeColonist).ToList();
                var slv = sorted.Where(e => !e.HasFreeColonist && e.HasSlave).ToList();
                var pri = sorted.Where(e => !e.HasFreeColonist && !e.HasSlave && e.HasPrisoner).ToList();
                var corpse = sorted.Where(e => !e.HasFreeColonist && !e.HasSlave && !e.HasPrisoner && e.HasCorpse).ToList();
                var packs = sorted.Where(e => !e.HasFreeColonist && !e.HasSlave && !e.HasPrisoner && !e.HasCorpse && e.HasGenepack).ToList();
                var enemy = sorted.Where(e => !e.HasFreeColonist && !e.HasSlave && !e.HasPrisoner && !e.HasCorpse && !e.HasGenepack).ToList();

                if (col.Count > 0) result.Add(new KeyValuePair<string, List<GeneEntry>>("Colonists", col));
                if (slv.Count > 0) result.Add(new KeyValuePair<string, List<GeneEntry>>("Slaves", slv));
                if (pri.Count > 0) result.Add(new KeyValuePair<string, List<GeneEntry>>("Prisoners", pri));
                if (corpse.Count > 0) result.Add(new KeyValuePair<string, List<GeneEntry>>("Corpses", corpse));
                if (packs.Count > 0) result.Add(new KeyValuePair<string, List<GeneEntry>>("Genepacks", packs));
                if (enemy.Count > 0) result.Add(new KeyValuePair<string, List<GeneEntry>>("Enemies", enemy));
            }
            return result;
        }

        private static List<GeneEntry> FilterEntries(List<GeneEntry> all, string query) => query.NullOrEmpty() ? all : all.Where(e => SearchParser.Matches(e.Def, query)).ToList();

        private static List<GeneEntry> SortEntries(List<GeneEntry> entries, SortMode mode)
        {
            switch (mode)
            {
                case SortMode.Alphabetical: return entries.OrderBy(e => e.Def.label).ToList();
                case SortMode.ComplexityHigh: return entries.OrderByDescending(e => e.Def.biostatCpx).ToList();
                case SortMode.MetabolismHigh: return entries.OrderByDescending(e => e.Def.biostatMet).ToList();
                case SortMode.MetabolismLow: return entries.OrderBy(e => e.Def.biostatMet).ToList();
                case SortMode.ArchiteCost: return entries.OrderByDescending(e => e.Def.biostatArc).ToList();
                default: return entries;
            }
        }

        private void RefreshCacheIfNeeded()
        {
            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (tick - _lastCacheTick < CacheInterval) return;
            _cached = CollectGenes();
            _lastCacheTick = tick;
        }

        private static List<GeneEntry> CollectGenes()
        {
            Map map = Find.CurrentMap;
            if (map == null) return new List<GeneEntry>();
            var dict = new Dictionary<GeneDef, GeneEntry>();

            // ── Player-controlled pawns ──────────────────────────────────────────
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (pawn.genes == null || pawn.Dead || !pawn.Spawned || !ShouldIncludePawn(pawn)) continue;

                PawnOrigin origin;
                if (pawn.IsFreeNonSlaveColonist) origin = PawnOrigin.Colonist;
                else if (pawn.IsSlaveOfColony) origin = PawnOrigin.Slave;
                else origin = PawnOrigin.Prisoner;

                AddCarrier(dict, pawn.genes.GenesListForReading, pawn.LabelShort, origin, pawn, false, false);
            }

            // ── Corpses ──────────────────────────────────────────────────────────
            foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse))
            {
                Corpse corpse = thing as Corpse;
                if (corpse == null || corpse.InnerPawn == null || corpse.InnerPawn.genes == null) continue;
                CompRottable rot = corpse.TryGetComp<CompRottable>();
                bool isFrozen = rot != null && rot.Stage == RotStage.Fresh && GenTemperature.RotRateAtTemperature(corpse.AmbientTemperature) < 0.001f;
                bool isRotting = rot != null && rot.Stage == RotStage.Rotting;
                AddCarrier(dict, corpse.InnerPawn.genes.GenesListForReading, corpse.InnerPawn.LabelShort + " (Corpse)", PawnOrigin.Corpse, corpse, isFrozen, isRotting);
            }

            // ── Genepacks: spawned on map ────────────────────────────────────────
            foreach (Thing thing in map.listerThings.ThingsOfDef(ThingDefOf.Genepack))
            {
                Genepack pack = thing as Genepack;
                if (pack?.GeneSet == null) continue;
                string label = pack.LabelNoCount + " (Genepack)";
                AddGenepackCarrier(dict, pack.GeneSet.GenesListForReading, label, pack);
            }

            // ── Genepacks: inside gene banks ─────────────────────────────────────
            foreach (Thing building in map.listerThings.ThingsOfDef(ThingDefOf.GeneBank))
            {
                CompGenepackContainer container = building.TryGetComp<CompGenepackContainer>();
                if (container == null) continue;
                foreach (Genepack pack in container.ContainedGenepacks)
                {
                    if (pack?.GeneSet == null) continue;
                    string label = pack.LabelNoCount + " (" + building.LabelCap + ")";
                    AddGenepackCarrier(dict, pack.GeneSet.GenesListForReading, label, building);
                }
            }

            // ── Enemy pawns ──────────────────────────────────────────────────────
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (pawn.genes == null || pawn.Dead || !pawn.Spawned) continue;
                if (pawn.Faction == null || !pawn.Faction.HostileTo(Faction.OfPlayer)) continue;
                if (pawn.RaceProps.Humanlike)
                    AddCarrier(dict, pawn.genes.GenesListForReading, pawn.LabelShort + " (Enemy)", PawnOrigin.Enemy, pawn, false, false);
            }

            return dict.Values.ToList();
        }


        private static void AddCarrier(Dictionary<GeneDef, GeneEntry> dict, List<Gene> genes, string label, PawnOrigin origin, Thing thing, bool frozen, bool rotting)
        {
            foreach (Gene gene in genes)
            {
                if (gene == null || gene.def == null) continue;
                if (!dict.TryGetValue(gene.def, out var entry)) { entry = new GeneEntry { Def = gene.def }; dict[gene.def] = entry; }
                entry.Carriers.Add(new GeneCarrier { Label = label, Origin = origin, Thing = thing, IsFrozen = frozen, IsRotting = rotting });
            }
        }

        private static void AddGenepackCarrier(Dictionary<GeneDef, GeneEntry> dict, List<GeneDef> geneDefs, string label, Thing thing)
        {
            foreach (GeneDef def in geneDefs)
            {
                if (def == null) continue;
                if (!dict.TryGetValue(def, out var entry)) { entry = new GeneEntry { Def = def }; dict[def] = entry; }
                entry.Carriers.Add(new GeneCarrier { Label = label, Origin = PawnOrigin.Genepack, Thing = thing, IsFrozen = false, IsRotting = false });
            }
        }


        private static bool ShouldIncludePawn(Pawn pawn) => pawn.IsColonistPlayerControlled || pawn.IsPrisonerOfColony || pawn.IsSlaveOfColony;

        private string GetSearchHelp()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("GENE LEDGER GUIDE".Colorize(ColoredText.TipSectionTitleColor));
            sb.AppendLine();
            sb.AppendLine("SEARCH SYNTAX:".Colorize(ColorLibrary.Aqua));
            sb.AppendLine("<color=#bbb>• Plain text matches label or category</color>");
            sb.AppendLine("<color=#bbb>• category:[name] - filter by category</color>");
            sb.AppendLine("<color=#bbb>• mod:[name] - filter by mod provider</color>");
            sb.AppendLine("<color=#bbb>• xeno:[name] - filter by xenotype name</color>");
            sb.AppendLine("<color=#bbb>• Metrics: c:<=3 (Cpx), m:>2 (Met), a:1 (Arc)</color>");
            sb.AppendLine("<color=#bbb>• Logic: &, |, ! and parentheses</color>");
            sb.AppendLine();
            sb.AppendLine("SEARCH SUGGESTIONS:".Colorize(ColorLibrary.Aqua));
            sb.AppendLine("<color=#bbb>• As you type, a suggestion panel appears</color>");
            sb.AppendLine("<color=#bbb>• Click a suggestion to autocomplete the prefix</color>");
            sb.AppendLine();
            sb.AppendLine("COLORS & ICONS:".Colorize(ColorLibrary.Aqua));
            sb.AppendLine("• " + "Cyan".Colorize(ColonistBorder) + ": Colonist carrier");
            sb.AppendLine("• " + "Amber".Colorize(PrisonerSlaveBorder) + ": Slave or Prisoner");
            sb.AppendLine("• " + "Gray".Colorize(CorpseBorder) + ": Corpse");
            sb.AppendLine("• " + "Purple".Colorize(GenepackBorder) + ": Genepack (map or gene bank)");
            sb.AppendLine("• " + "Red".Colorize(EnemyBorder) + ": Enemy pawn (toggle off by default)");
            sb.AppendLine("• " + "❄ Frozen".Colorize(new Color(0.4f, 0.8f, 1f)) + ", " + "~ Rotting".Colorize(new Color(0.7f, 0.9f, 0.3f)));
            sb.AppendLine();
            sb.AppendLine("INTERACTION:".Colorize(ColorLibrary.Aqua));
            sb.AppendLine("<color=#bbb>• Left-click: View info card</color>");
            sb.AppendLine("<color=#bbb>• Right-click gene: Open context menu (Apply Ability, Go To)</color>");
            sb.AppendLine("<color=#bbb>• Right-click search: Clear all text</color>");
            sb.AppendLine("<color=#bbb>• Click Legend: Toggle visibility of that source (Enemy is off by default)</color>");
            return sb.ToString();
        }

        private static string BuildCarrierTooltip(GeneEntry entry)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("Found in: ".Colorize(ColoredText.TipSectionTitleColor));
            sb.AppendLine(string.Join(", ", entry.Carriers.Select(c => c.Label).Distinct()));
            if (entry.Carriers.Any(c => c.IsFrozen || c.IsRotting))
            {
                sb.AppendLine();
                foreach (var c in entry.Carriers.Where(c => c.IsFrozen || c.IsRotting))
                    sb.AppendLine("  " + c.Label + ": " + (c.IsFrozen ? "❄ Frozen" : "~ Rotting").Colorize(c.IsFrozen ? new Color(0.4f, 0.8f, 1f) : new Color(0.7f, 0.9f, 0.3f)));
            }
            return sb.ToString().TrimEnd();
        }
    }
}

using System;
using System.Text;
using ArrowCanvas.Puzzle;

namespace ArrowCanvas.Content
{
    /// <summary>
    /// Authoring-time campaign builder. Generates several seeded candidates per level and keeps the valid one closest to
    /// the slot's target difficulty. Used by the editor bulk generator; the shipped game only loads the bundled output.
    /// </summary>
    public static class CampaignBuilder
    {
        public const int CandidatesPerLevel = 6;

        public static LevelData Build(int levelNumber, PictureCatalogData catalog, StringBuilder log = null)
        {
            var slot = CampaignPlan.GetSlot(levelNumber);
            string tutorialKey = CampaignPlan.TutorialKey(levelNumber);

            if (TutorialLevels.IsHandAuthored(levelNumber))
                return BuildHandAuthored(levelNumber, slot, tutorialKey);

            var settings = CampaignPlan.GetSettings(slot);
            string pictureId = string.Empty;
            if (slot.IsPicture)
            {
                var entry = PictureCatalogDefaults.Campaign[slot.PictureIndex];
                var def = catalog?.Find(entry.Id);
                if (def == null) throw new InvalidOperationException($"Picture '{entry.Id}' missing from catalog (run the silhouette importer).");
                pictureId = def.id;
                FitPictureBoard(settings, def, CampaignPlan.PictureTargetCells(slot));
            }

            int target = CampaignPlan.TargetScore(slot);
            GenerationResult best = null;
            ulong bestSeed = 0;
            int bestCost = int.MaxValue;
            // Picture finales are capped by board size and silhouette shape, so search wider for a hard layout.
            int candidates = slot.IsPicture ? CandidatesPerLevel * 2 : CandidatesPerLevel;
            for (int k = 0; k < candidates; k++)
            {
                ulong seed = CampaignPlan.CandidateSeed(levelNumber, k);
                var r = LevelGenerator.Generate(settings, seed);
                if (r.RemovalOrder.Length == 0) continue; // never accept anything the solver did not verify
                int cost = Math.Abs(r.Difficulty.score - target) + (r.Success ? 0 : 1000);
                if (slot.IsPicture) cost += (100 - r.FillPercent) * 6;
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = r;
                    bestSeed = seed;
                }
            }
            if (best == null) throw new InvalidOperationException($"Level {levelNumber}: no valid candidate generated.");

            log?.AppendLine($"L{levelNumber:000} {slot.Tier,-12} ch{slot.ChapterIndex,3} {settings.Width}x{settings.Height} arrows={best.Difficulty.arrowCount} fill={best.FillPercent}% chain={best.Difficulty.longestChain} free={best.Difficulty.initiallyFree} score={best.Difficulty.score} target={target} ok={best.Success}{(slot.IsPicture ? " pic=" + pictureId : "")}");

            var tier = slot.IsTutorial ? DifficultyTier.Beginner : slot.Tier;
            return LevelGenerator.ToLevelData(best, settings, CampaignPlan.LevelId(levelNumber), LevelMode.Campaign,
                levelNumber, tier, slot.ChapterIndex, unchecked((long)bestSeed), pictureId, tutorialKey);
        }

        /// <summary>Grows the square board until the silhouette mask contains at least targetCells cells.</summary>
        public static void FitPictureBoard(GeneratorSettings settings, PictureDefinition def, int targetCells)
        {
            int size = settings.Width;
            bool[] mask;
            while (true)
            {
                mask = PictureMasks.Fit(def.mask, def.maskSize, size, size, size >= 14 ? 1 : 0);
                if (PictureMasks.Count(mask) >= targetCells || size >= CampaignPlan.MaxPictureBoardSize) break;
                size++;
            }
            settings.Width = size;
            settings.Height = size;
            settings.Mask = mask;
        }

        private static LevelData BuildHandAuthored(int levelNumber, LevelSlot slot, string tutorialKey)
        {
            var arrows = TutorialLevels.Arrows(levelNumber, out int w, out int h);
            var board = new BoardModel(w, h, arrows);
            var solve = PuzzleSolver.Solve(board);
            if (!solve.Solvable) throw new InvalidOperationException($"Hand-authored level {levelNumber} is unsolvable.");
            var result = new GenerationResult
            {
                Success = true,
                Arrows = arrows,
                RemovalOrder = solve.SolutionIds,
                Difficulty = DifficultyEvaluator.Evaluate(board),
                FillPercent = board.OccupiedCellCount() * 100 / (w * h)
            };
            var settings = new GeneratorSettings { Width = w, Height = h };
            return LevelGenerator.ToLevelData(result, settings, CampaignPlan.LevelId(levelNumber), LevelMode.Campaign,
                levelNumber, DifficultyTier.Beginner, slot.ChapterIndex, 0, string.Empty, tutorialKey);
        }
    }
}

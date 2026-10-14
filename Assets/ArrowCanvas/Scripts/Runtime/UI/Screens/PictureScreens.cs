using ArrowCanvas.Content;
using ArrowCanvas.Core;
using ArrowCanvas.Modes;
using ArrowCanvas.Services;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowCanvas.UI.Screens
{
    public sealed class PictureCategoriesScreen : UIScreen
    {
        public override string BackgroundName => "picture_gallery";
        public override bool AllowsMenuBanner => true;
        private RectTransform _list;

        protected override void Build()
        {
            var body = ScreenKit.Layout(this, "pictures.title");
            _list = UIFactory.ScrollList(body, "Categories", 22, new RectOffset(40, 40, 10, 140));
            UIFactory.Stretch((RectTransform)_list.parent.parent);
        }

        public override void OnShow(object arg) => Refresh();

        public override void Refresh()
        {
            if (_list == null) return;
            UIFactory.Clear(_list);
            var intro = ScreenKit.Label(_list, "pictures.intro", TextSize.Small, ThemeRole.MutedText, TextAlignmentOptions.Center, false, 110);
            intro.textWrappingMode = TextWrappingModes.Normal;
            var pics = Services.Pictures;
            string[] icons = { "gallery", "heart", "home", "achievements", "star" };
            ThemeRole[] roles = { ThemeRole.Positive, ThemeRole.Error, ThemeRole.Primary, ThemeRole.Secondary, ThemeRole.Reward };
            for (int i = 0; i < 5; i++)
            {
                var cat = (PictureCategory)i;
                int got = pics.UnlockedCount(cat), total = pics.TotalCount(cat);
                ScreenKit.RowButton(_list, icons[i], "category." + i,
                    () => UIContext.T(cat == PictureCategory.SpecialCollections ? "category.special_sub" : "category.sub"),
                    () => Screens.Show<PictureGalleryScreen>(cat), roles[i], 180, () => $"{got}/{total}");
            }
        }
    }

    public sealed class PictureGalleryScreen : UIScreen
    {
        public override string BackgroundName => "picture_gallery";
        public override bool AllowsMenuBanner => true;
        private PictureCategory _category;
        private RectTransform _grid;

        protected override void Build()
        {
            var body = ScreenKit.Layout(this, null, true, true, () => UIContext.T("category." + (int)_category));
            var content = UIFactory.ScrollList(body, "Gallery", 0, new RectOffset(36, 36, 10, 140));
            UIFactory.Stretch((RectTransform)content.parent.parent);
            _grid = UIFactory.Rect(content, "Grid");
            var g = _grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(316, 400);
            g.spacing = new Vector2(20, 24);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 3;
            g.childAlignment = TextAnchor.UpperCenter;
            var fit = _grid.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        public override void OnShow(object arg)
        {
            if (arg is PictureCategory c) _category = c;
            Refresh();
        }

        public override void Refresh()
        {
            if (_grid == null) return;
            UIFactory.Clear(_grid);
            var pics = Services.Pictures;
            foreach (var def in pics.InCategory(_category)) BuildTile(def, pics.IsUnlocked(def, _category));
            LocalizedText.RefreshAll();
        }

        private void BuildTile(PictureDefinition def, bool unlocked)
        {
            var cfg = UIContext.Config;
            bool special = _category == PictureCategory.SpecialCollections;
            var tile = UIFactory.Panel(_grid, def.id, ThemeRole.Surface, 0.92f);
            var btn = tile.gameObject.AddComponent<Button>();
            btn.targetGraphic = tile;
            btn.onClick.AddListener(() => Screens.ShowOverlay<PictureDetailOverlay>(new PictureDetailOverlay.Args { Picture = def, Unlocked = unlocked, Special = special }));
            tile.gameObject.AddComponent<ButtonFeedback>();
            var frame = UIFactory.Art(tile.transform, "Frame", cfg.GetSprite(unlocked ? (special ? "frame_featured" : "frame_unlocked") : "frame_locked"));
            UIFactory.Anchor(frame.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(292, 292));
            if (unlocked)
            {
                var art = UIFactory.Art(frame.transform, "Art", cfg.GetSprite(PicturePuzzleManager.RevealSpriteName(def)));
                UIFactory.Stretch(art.rectTransform, 30, 30, 30, 30);
            }
            else
            {
                var mask = UIFactory.Image(frame.transform, "Silhouette", cfg.GetSprite(PicturePuzzleManager.MaskSpriteName(def)), ThemeRole.MutedText, 0.35f);
                mask.preserveAspect = true;
                UIFactory.Stretch(mask.rectTransform, 50, 50, 50, 50);
                var lockIcon = UIFactory.Icon(frame.transform, "lock", ThemeRole.Text, 64);
                UIFactory.Anchor(lockIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64, 64));
            }
            var label = UIFactory.Text(tile.transform, null, TextSize.Caption, unlocked ? ThemeRole.Text : ThemeRole.MutedText, TextAlignmentOptions.Center, unlocked);
            UIFactory.Anchor(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 16), new Vector2(300, 80));
            label.text = unlocked ? UIContext.T(def.nameKey) : special ? UIContext.T("gallery.sunday_locked") : UIContext.F("gallery.level_locked", def.campaignLevel);
        }
    }

    public sealed class PictureDetailOverlay : UIScreen
    {
        public sealed class Args
        {
            public PictureDefinition Picture;
            public bool Unlocked;
            public bool Special;
        }

        public override bool IsOverlay => true;
        private Image _art, _silhouette;
        private TextMeshProUGUI _name, _sub;
        private Button _play, _share;
        private Args _args;

        protected override void Build()
        {
            var c = ScreenKit.Dialog(this, 940, true);
            var frame = UIFactory.Rect(c, "Frame");
            UIFactory.Size(frame, -1, 640);
            _art = UIFactory.Art(frame, "Art", null);
            UIFactory.Stretch(_art.rectTransform, 40, 40, 0, 0);
            _silhouette = UIFactory.Image(frame, "Silhouette", null, ThemeRole.MutedText, 0.4f);
            _silhouette.preserveAspect = true;
            UIFactory.Stretch(_silhouette.rectTransform, 100, 100, 60, 60);
            _name = ScreenKit.Label(c, null, TextSize.Title, ThemeRole.Text, TextAlignmentOptions.Center, true, 90);
            _sub = ScreenKit.Label(c, null, TextSize.Small, ThemeRole.MutedText, TextAlignmentOptions.Center, false, 90);
            _play = UIFactory.Button(c, null, ButtonStyle.Primary, Play, "play", 130, TextSize.Body,
                () => _args == null ? "" : UIContext.F(_args.Unlocked ? "gallery.replay_level" : "gallery.play_level", _args.Picture.campaignLevel));
            _share = UIFactory.Button(c, "reveal.share", ButtonStyle.Secondary, Share, "share", 116);
            UIFactory.Button(c, "common.close", ButtonStyle.Ghost, () => Screens.CloseOverlay(this), "close", 110);
        }

        public override void OnShow(object arg)
        {
            _args = arg as Args;
            if (_args == null) return;
            var def = _args.Picture;
            var cfg = UIContext.Config;
            _art.sprite = _args.Unlocked ? cfg.GetSprite(PicturePuzzleManager.RevealSpriteName(def)) : null;
            _art.enabled = _art.sprite != null;
            _silhouette.sprite = cfg.GetSprite(PicturePuzzleManager.MaskSpriteName(def));
            _silhouette.enabled = !_args.Unlocked && _silhouette.sprite != null;
            _name.text = _args.Unlocked ? UIContext.T(def.nameKey) : UIContext.T("gallery.mystery");
            _sub.text = UIContext.T("category." + def.category) + (_args.Special ? " • " + UIContext.T("category.4") : string.Empty);
            bool levelOpen = Services.Campaign.IsUnlocked(def.campaignLevel);
            _play.gameObject.SetActive(def.campaignLevel > 0 && levelOpen);
            _share.gameObject.SetActive(_args.Unlocked);
            LocalizedText.RefreshAll();
        }

        private void Play()
        {
            Screens.CloseOverlay(this);
            GameManager.Instance.PlayCampaign(_args.Picture.campaignLevel);
        }

        private void Share()
        {
            var loc = Services.Localization;
            ShareService.ShareText(loc.Get("share.subject"), loc.Format("share.gallery", loc.Get(_args.Picture.nameKey)));
        }
    }
}

using ArrowCanvas.Config;
using ArrowCanvas.Core;
using TMPro;
using UnityEngine;

namespace ArrowCanvas.UI.Screens
{
    /// <summary>
    /// Store-update prompt. Optional: "Update" / "Later". Required: "Update" only, and the back button cannot dismiss
    /// it (the installed version is no longer supported). Text can be overridden from Remote Config.
    /// </summary>
    public sealed class UpdateOverlay : UIScreen
    {
        public override bool IsOverlay => true;
        private TextMeshProUGUI _title, _body;
        private GameObject _later;
        private UpdateDecision _decision;

        protected override void Build()
        {
            var c = ScreenKit.Dialog(this, 900);
            var icon = UIFactory.Icon(c, "next", ThemeRole.Primary, 120);
            icon.rectTransform.localRotation = Quaternion.Euler(0, 0, 90); // up arrow
            _title = ScreenKit.Label(c, null, TextSize.Title, ThemeRole.Text, TextAlignmentOptions.Center, true, 90);
            _body = ScreenKit.Paragraph(c, null, TextSize.Small);
            UIFactory.Button(c, "update.now", ButtonStyle.Primary, () => Services.Updates.OpenStore(_decision), "play", 140, TextSize.Heading);
            _later = UIFactory.Button(c, "update.later", ButtonStyle.Ghost, () =>
            {
                Services.Updates.Later(_decision);
                Screens.CloseOverlay(this);
            }, null, 110).gameObject;
        }

        public override void OnShow(object arg)
        {
            _decision = arg is UpdateDecision d ? d : UpdateDecision.Optional;
            bool required = _decision == UpdateDecision.Required;
            var loc = Services.Localization;
            _title.text = loc.Get(required ? "update.required_title" : "update.available_title");
            string custom = Services.Updates.CustomMessage;
            _body.text = !string.IsNullOrWhiteSpace(custom) ? custom : loc.Get(required ? "update.required_body" : "update.available_body");
            _later.SetActive(!required);
            Services.Updates.MarkShown(_decision);
        }

        public override bool OnBack()
        {
            if (_decision == UpdateDecision.Required) return true; // cannot be dismissed
            Services.Updates.Later(_decision);
            Screens.CloseOverlay(this);
            return true;
        }
    }
}

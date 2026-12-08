using System;
using TMPro;

namespace ArrowCanvas.UI.Screens
{
    /// <summary>
    /// "Rate ArrowCanvas" prompt between levels (timing in <see cref="Economy.ReviewPromptRules"/>). Neutral wording
    /// and the same two choices for everyone, as Google Play's review policy requires (no "do you like it?" gating).
    /// The argument is the action to continue with (the next level or Home) once the player has chosen.
    /// </summary>
    public sealed class ReviewOverlay : UIScreen
    {
        public override bool IsOverlay => true;
        private Action _then;

        protected override void Build()
        {
            var c = ScreenKit.Dialog(this, 900);
            UIFactory.Icon(c, "star", ThemeRole.Reward, 120);
            ScreenKit.Label(c, "review.title", TextSize.Title, ThemeRole.Text, TextAlignmentOptions.Center, true, 90);
            ScreenKit.Paragraph(c, "review.body", TextSize.Small);
            UIFactory.Button(c, "review.rate", ButtonStyle.Primary, () =>
            {
                Services.Review.RateNow();
                Close();
            }, "star", 140, TextSize.Heading);
            UIFactory.Button(c, "review.later", ButtonStyle.Ghost, Later, null, 110);
        }

        public override void OnShow(object arg)
        {
            _then = arg as Action;
            Services.Review.Shown();
        }

        public override bool OnBack()
        {
            Later();
            return true;
        }

        private void Later()
        {
            Services.Review.Later();
            Close();
        }

        private void Close()
        {
            var then = _then;
            _then = null;
            Screens.CloseOverlay(this);
            then?.Invoke();
        }
    }
}

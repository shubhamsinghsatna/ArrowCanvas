using System;

namespace ArrowCanvas.Ads
{
    /// <summary>
    /// SDK-independent bookkeeping for one rewarded-ad showing, so the ordering rules are unit-testable:
    /// <list type="bullet">
    /// <item>The outcome is reported exactly once.</item>
    /// <item>"Rewarded" requires the SDK's reward callback; closing the ad alone is never a reward.</item>
    /// <item>Some mediated networks deliver the reward callback shortly AFTER the close callback. When the ad
    /// closes without a reward yet, the caller waits a short grace period (<see cref="GraceSeconds"/>) and then
    /// calls <see cref="GraceExpired"/>; a reward arriving inside that window still counts.</item>
    /// </list>
    /// </summary>
    public sealed class RewardedShowFlow
    {
        public const float GraceSeconds = 1.5f;

        private Action<RewardedOutcome> _onComplete;
        private bool _earned, _closed;

        public bool IsActive => _onComplete != null;

        public void Begin(Action<RewardedOutcome> onComplete)
        {
            _onComplete = onComplete ?? (_ => { });
            _earned = false;
            _closed = false;
        }

        public void Rewarded()
        {
            if (!IsActive) return;
            _earned = true;
            if (_closed) Finish(RewardedOutcome.Rewarded);
        }

        /// <summary>Returns true when the caller must wait <see cref="GraceSeconds"/> and then call <see cref="GraceExpired"/>.</summary>
        public bool Closed()
        {
            if (!IsActive) return false;
            _closed = true;
            if (_earned)
            {
                Finish(RewardedOutcome.Rewarded);
                return false;
            }
            return true;
        }

        public void GraceExpired()
        {
            if (IsActive) Finish(_earned ? RewardedOutcome.Rewarded : RewardedOutcome.DismissedEarly);
        }

        public void Failed()
        {
            if (IsActive) Finish(RewardedOutcome.Unavailable);
        }

        private void Finish(RewardedOutcome outcome)
        {
            var cb = _onComplete;
            _onComplete = null;
            cb(outcome);
        }
    }
}

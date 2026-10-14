using System;
using ArrowCanvas.Persistence;
using UnityEngine;
#if ARROWCANVAS_ADMOB
using GoogleMobileAds.Ump.Api;
#endif

namespace ArrowCanvas.Ads
{
    /// <summary>
    /// Google User Messaging Platform (UMP) consent flow. Ads are only initialised after the consent information has
    /// been gathered and CanRequestAds is true. A privacy-options entry point is exposed in Settings whenever UMP
    /// reports it is required. Without the SDK (editor) it behaves as "consent not required".
    /// </summary>
    public sealed class ConsentManager
    {
        private readonly AdsSave _save;

        public ConsentManager(AdsSave save) => _save = save;

        public bool CanRequestAds { get; private set; }
        public bool PrivacyOptionsRequired { get; private set; }
        public bool Gathered { get; private set; }

        public void Gather(Action<bool> onDone)
        {
#if ARROWCANVAS_ADMOB && !UNITY_EDITOR
            var request = new ConsentRequestParameters();
            ConsentInformation.Update(request, updateError =>
            {
                if (updateError != null)
                {
                    Debug.LogWarning("[Consent] Update failed: " + updateError.Message);
                    Finish(onDone);
                    return;
                }
                ConsentForm.LoadAndShowConsentFormIfRequired(formError =>
                {
                    if (formError != null) Debug.LogWarning("[Consent] Form error: " + formError.Message);
                    Finish(onDone);
                });
            });
#else
            Finish(onDone);
#endif
        }

        private void Finish(Action<bool> onDone)
        {
#if ARROWCANVAS_ADMOB && !UNITY_EDITOR
            CanRequestAds = ConsentInformation.CanRequestAds();
            PrivacyOptionsRequired = ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
#else
            CanRequestAds = true;
            PrivacyOptionsRequired = false;
#endif
            Gathered = true;
            _save.consentStatus = CanRequestAds ? 1 : 2;
            onDone?.Invoke(CanRequestAds);
        }

        /// <summary>Re-opens the UMP privacy options form so the user can change their choice at any time.</summary>
        public void ShowPrivacyOptions(Action<bool> onClosed)
        {
#if ARROWCANVAS_ADMOB && !UNITY_EDITOR
            ConsentForm.ShowPrivacyOptionsForm(error =>
            {
                if (error != null) Debug.LogWarning("[Consent] Privacy options error: " + error.Message);
                CanRequestAds = ConsentInformation.CanRequestAds();
                _save.consentStatus = CanRequestAds ? 1 : 2;
                onClosed?.Invoke(CanRequestAds);
            });
#else
            Debug.Log("[Consent] Privacy options form (editor: not required).");
            onClosed?.Invoke(CanRequestAds);
#endif
        }

        /// <summary>Debug-only reset of consent state for QA of the consent flow.</summary>
        public void ResetForTesting()
        {
#if ARROWCANVAS_ADMOB && !UNITY_EDITOR
            ConsentInformation.Reset();
#endif
            Gathered = false;
            _save.consentStatus = 0;
        }
    }
}

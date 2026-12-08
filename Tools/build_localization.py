"""Builds Assets/ArrowCanvas/Resources/Localization/*.json from the dictionaries below.

Run:  python Tools/build_localization.py
Edit strings here (not in the generated JSON) so the files always stay well-formed.
Controllers never hard-code display text; they reference these keys.
"""
import json
import os

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'ArrowCanvas', 'Resources', 'Localization')

EN = {
    # common / splash / toasts
    "common.cancel": "Cancel", "common.close": "Close",
    "splash.tagline": "Curve. Think. Escape.", "app.wordmark": "ARROWCANVAS",
    "toast.level_locked": "Finish the previous level to unlock this one.",
    "toast.chapter_locked": "Complete the previous chapter first.",
    "toast.achievement": "Achievement unlocked: {0}",
    # home
    "home.continue": "Continue", "home.continue_resume": "Resume your unfinished puzzle",
    "home.continue_level": "Level {0} - {1}",
    "home.journey": "Classic Journey", "home.journey_sub": "{0}/{1} levels - {2} stars",
    "home.daily": "Daily Challenge", "home.daily_ready": "Today's puzzle is ready",
    "home.daily_done": "Completed today - come back tomorrow",
    "home.pictures": "Picture Puzzles", "home.pictures_sub": "{0}/{1} pictures collected",
    "home.themes": "Shop", "home.stats": "Stats", "home.howto": "Help",
    # journey
    "journey.title": "Classic Journey", "journey.levels_range": "Levels {0}-{1} - learn the rules",
    "journey.chapter_sub": "Chapter {0} - levels {1}-{2}", "journey.stars": "{0}/{1} stars",
    "levels.subtitle": "{0}/{1} stars in this chapter",
    "levels.legend": "Each chapter: Beginner x2, Intermediate x3, Advanced x2, then an Expert picture finale.",
    "chapter.intro": "Introduction",
    # tiers
    "tier.intro": "Tutorial", "tier.beginner": "Beginner", "tier.intermediate": "Intermediate",
    "tier.advanced": "Advanced", "tier.expert": "Expert", "tier.specialpicture": "Picture Special",
    # HUD
    "hud.level": "Level {0}", "hud.daily": "Daily {0}", "hud.demo": "Practice {0}", "hud.picture": "Picture",
    "hud.arrows_left": "arrows left", "hud.combo": "Combo x{0}!", "hud.blocked": "Blocked! {0} chances left",
    "hud.blocked_last": "Blocked! Last chance - look carefully",
    # hints / restart
    "hint.none": "No safe move found - nothing was charged.",
    "hint.no_ad_title": "No ad available right now",
    "hint.no_ad_body": "Hints come from a short ad. While none is available you can use a saved hint (you have {0}) or {1} coins (you have {2}).",
    "hint.use_saved": "Use a saved hint", "hint.use_coins": "Use coins", "hint.open_shop": "Get hints in the shop",
    "hint.badge_ad": "AD", "hint.already": "Tap the glowing arrow - it's free to go.",
    "restart.title": "Restart puzzle?",
    "restart.body": "The board resets. Restarting is always free and never repeats rewards.",
    "restart.confirm": "Restart",
    # pause
    "pause.title": "Paused", "pause.resume": "Resume", "pause.restart": "Restart", "pause.settings": "Settings",
    "pause.home": "Home", "pause.music": "Music", "pause.sounds": "Sounds", "pause.vibration": "Vibration",
    "pause.toggle": "{0}: {1}",
    # complete
    "complete.title": "Level complete!", "complete.perfect": "Perfect clear!",
    "complete.time": "Time {0}", "complete.accuracy_perfect": "No mistakes, no hints",
    "complete.accuracy": "Mistakes: {0}  -  Hints: {1}",
    "complete.no_repeat_reward": "Rewards for this puzzle were already collected.",
    "complete.new_best": "New best time!", "complete.double": "Double coins (watch ad)",
    "complete.next": "Next level", "complete.continue": "Continue", "complete.replay": "Replay",
    "complete.home": "Home",
    # failed
    "failed.title": "Out of chances",
    "failed.body": "No worries - your progress and rewards are safe. Try again for free.",
    "failed.retry": "Try again", "failed.extra_chance": "+1 chance (watch ad)",
    "ads.optional_note": "Ads are always optional.",
    "ads.unavailable": "No ad available right now. You can keep playing as normal.",
    "ads.dismissed": "The ad was closed early, so no reward was given.",
    # reveal / share
    "reveal.title": "Picture revealed!", "reveal.unlocked": "Added to your gallery (+25 coins)",
    "reveal.special_unlocked": "Sunday special edition added to your gallery",
    "reveal.already": "Already in your gallery",
    "reveal.share": "Share", "reveal.continue": "Continue",
    "share.subject": "ArrowCanvas: Tap Escape",
    "share.picture": "I revealed the {0} picture in ArrowCanvas: Tap Escape with {1} stars in {2}!",
    "share.gallery": "Look what I collected in ArrowCanvas: Tap Escape - the {0} picture!",
    # daily
    "daily.title": "Daily Challenge", "daily.streak": "{0} day streak", "daily.best": "Best: {0}",
    "daily.today": "Today, {0}", "daily.today_sub": "{0} - {1}",
    "daily.play_today": "Play today's puzzle", "daily.replay_today": "Replay today's puzzle",
    "daily.ad_bonus": "Daily bonus +{0} coins (watch ad)",
    "daily.legend": "Tick = completed, star = perfect, x = missed. Past days can be practised; "
                    "only same-day clears extend your streak.",
    "daily.future_locked": "That puzzle is not available yet.",
    "daily.reminder_on": "Daily reminder: on", "daily.reminder_off": "Daily reminder: off",
    "daily.reminder_denied": "Notifications are disabled for this app in system settings.",
    "notify.title": "Your daily puzzle is ready",
    "notify.body": "A fresh ArrowCanvas challenge is waiting. Keep your streak alive!",
    # pictures
    "pictures.title": "Picture Puzzles",
    "pictures.intro": "Every chapter ends with a picture puzzle. Clear all arrows to reveal the artwork "
                      "and add it to your collection.",
    "category.0": "Animals", "category.1": "Emojis & Symbols", "category.2": "Landmarks",
    "category.3": "Original Characters", "category.4": "Special Collections",
    "category.sub": "Unlocked through the Classic Journey",
    "category.special_sub": "Sunday Picture Challenge editions",
    "gallery.level_locked": "Level {0}", "gallery.sunday_locked": "Sunday special",
    "gallery.mystery": "Mystery picture",
    "gallery.play_level": "Play level {0}", "gallery.replay_level": "Replay level {0}",
    # shop
    "shop.title": "Shop", "shop.themes": "Themes", "shop.themes_note": "Themes only change colours, never difficulty.",
    "shop.price": "{0} coins", "shop.select": "Select", "shop.selected": "Selected", "shop.buy": "Buy",
    "shop.confirm_title": "Unlock theme?", "shop.confirm_theme": "Unlock {0} for {1} coins?",
    "shop.need_coins": "You need {0} more coins.", "shop.boosts": "Boosts",
    "shop.hint_pack": "{0} hints", "shop.hints_owned": "You own {0} hints", "shop.free_coins": "Free daily coins",
    "theme.midnight_neon": "Midnight Neon", "theme.calm_light": "Calm Light", "theme.ocean_blue": "Ocean Blue",
    "theme.sunset_glow": "Sunset Glow", "theme.royal_gold": "Royal Gold", "theme.forest_mint": "Forest Mint",
    # stats
    "stats.title": "Statistics", "stats.levels": "Levels completed", "stats.stars": "Total stars",
    "stats.perfect": "Perfect clears", "stats.arrows": "Arrows removed", "stats.mistakes": "Mistakes",
    "stats.hints": "Hints used", "stats.playtime": "Play time", "stats.dailies": "Daily challenges",
    "stats.streak": "Streak / best", "stats.pictures": "Pictures", "stats.combo": "Best combo",
    "stats.fastest": "Fastest clear", "stats.achievements": "Achievements", "stats.done": "Done",
    # settings
    "settings.title": "Settings", "settings.audio": "Sound", "settings.music": "Music volume",
    "settings.sfx": "Effects volume", "settings.ui": "Button sounds", "settings.mute_music": "Mute music",
    "settings.mute_sfx": "Mute effects", "settings.haptics": "Vibration", "settings.on": "On", "settings.off": "Off",
    "settings.accessibility": "Accessibility", "settings.reduced_motion": "Reduced motion",
    "settings.reduced_motion_desc": "Shorter, calmer animations without shaking or ripples.",
    "settings.high_contrast": "High contrast", "settings.high_contrast_desc": "Stronger colours and plain backgrounds.",
    "settings.combo": "Show combo messages", "settings.language": "Language",
    "settings.coming_soon": "coming soon", "settings.language_soon": "This language is not available yet.",
    "settings.more": "More", "settings.howto": "How to play", "settings.privacy": "Privacy, ads & data",
    # how to play
    "howto.title": "How to play",
    "howto.step1.title": "Tap to escape",
    "howto.step1.body": "Tap an arrow to send it off the board in the direction its head points.",
    "howto.step2.title": "Clear the path",
    "howto.step2.body": "An arrow can only leave if nothing sits in the straight line in front of its head. "
                        "Free the blockers first.",
    "howto.step3.title": "Mind your hearts",
    "howto.step3.body": "Tapping a blocked arrow costs one of your 3 chances. Restarting is always free.",
    "howto.step4.title": "Hints",
    "howto.step4.body": "Hints highlight an arrow that is safe to tap. Watch a short ad for each hint; saved hints and coins work when no ad is available.",
    "howto.step5.title": "Zoom and inspect",
    "howto.step5.body": "Pinch to zoom, drag to pan, double-tap empty space to reset. Long-press to inspect without risk.",
    "howto.step6.title": "Reveal pictures",
    "howto.step6.body": "Picture puzzles hide artwork. Clear every arrow to add it to your gallery.",
    "howto.demos": "Practice puzzles", "howto.demo1": "Practice 1 - first steps", "howto.demo2": "Practice 2 - curves",
    "howto.demo3": "Practice 3 - winding", "howto.start": "Start playing",
    # privacy
    "privacy.title": "Privacy, ads & data",
    "privacy.body": "ArrowCanvas works fully offline. There are no accounts and no game servers: your progress is "
                    "stored only on this device.\n\nThe free version shows ads through Unity LevelPlay and its "
                    "ad partners, which may use your device's advertising ID to show and measure ads. Ads are "
                    "optional for every reward and are never shown during a puzzle.",
    "privacy.ads": "Ad preferences", "privacy.ad_options": "Privacy & consent options",
    "privacy.ad_options_desc": "Review or change how ad partners may use your data.",
    "privacy.do_not_sell": "Do not sell or share my info",
    "privacy.do_not_sell_desc": "Limits ads to non-personalised ones (US privacy laws).",
    "privacy.analytics": "Share anonymous usage statistics",
    "privacy.analytics_desc": "Helps us balance levels and fix problems. No account or name.",
    "update.available_title": "Update available",
    "update.available_body": "A new version of ArrowCanvas is ready with fixes and improvements. Update now?",
    "update.required_title": "Update required",
    "update.required_body": "This version is no longer supported. Please update to keep playing - your progress is kept.",
    "update.now": "Update", "update.later": "Later",
    "privacy.policy": "Privacy policy", "privacy.updated": "Preferences updated.",
    "privacy.data": "Your data", "privacy.export": "Export backup",
    "privacy.exported": "Backup copied to clipboard and saved on device.",
    "privacy.import": "Import backup from clipboard", "privacy.import_title": "Replace progress?",
    "privacy.import_body": "Your current progress will be replaced by the backup in your clipboard.",
    "privacy.import_confirm": "Replace progress", "privacy.imported": "Backup restored.",
    "privacy.import_invalid": "The clipboard does not contain a valid ArrowCanvas backup.",
    "privacy.import_newer": "This backup was made by a newer version of the game. Please update first.",
    "privacy.reset": "Reset all progress", "privacy.reset_title": "Reset progress?",
    "privacy.reset_body": "All levels, stars, coins, pictures and themes will be erased from this device.",
    "privacy.reset_confirm": "Yes, reset", "privacy.reset_title2": "Are you absolutely sure?",
    "privacy.reset_body2": "This cannot be undone. Export a backup first if you might want it back.",
    "privacy.reset_final": "Erase everything", "privacy.reset_done": "Progress has been reset.",
}

CHAPTERS = ["Neon Alley", "Paper Lanterns", "Coral Current", "Spice Market", "Glass Garden", "Monsoon Rooftops",
            "Clockwork Lane", "Starlit Dunes", "Lotus Lake", "Circuit City", "Aurora Ridge", "Tea Terraces",
            "Midnight Metro", "Origami Peaks", "Comet Harbor", "Jade Canyon", "Festival Lights", "Silent Glacier",
            "Royal Courtyard", "Thunder Plains", "Crystal Caverns", "Sky Bridges", "Galaxy Gardens", "Grand Canvas"]
for i, n in enumerate(CHAPTERS):
    EN[f"chapter.name.{i}"] = n
for i, d in enumerate(["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"]):
    EN[f"day.short.{i}"] = d
for i, d in enumerate(["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"]):
    EN[f"weekday.{i}"] = d

TUTORIAL = [
    "Tap an arrow to slide it off the board. Every arrow here has a clear path - tap them all!",
    "An arrow can only leave if nothing is in front of its head. Free the blocking arrow first.",
    "Curved arrows glide along their own body. Only the direction of the head matters.",
    "Tapping a blocked arrow costs a heart. You have 3 per puzzle - look before you tap.",
    "Plan the order: clearing one arrow often frees several others.",
    "Bigger board! Pinch to zoom, drag to pan, double-tap empty space to reset. Long-press to inspect.",
    "Stuck? The hint button highlights a safe arrow. You start with 3 free hints.",
    "Picture puzzle! These arrows form a hidden picture. Clear them all to reveal it.",
]
for i, t in enumerate(TUTORIAL):
    EN[f"tutorial.level{i + 1}"] = t

PICTURES = {"cat": "Cat", "dog": "Dog", "elephant": "Elephant", "fox": "Fox", "butterfly": "Butterfly",
            "dolphin": "Dolphin", "owl": "Owl", "panda": "Panda", "heart": "Heart", "smiley_face": "Smiley Face",
            "star": "Star", "rocket": "Rocket", "crown": "Crown", "taj_mahal": "Taj Mahal",
            "eiffel_tower": "Eiffel Tower", "statue_of_liberty": "Statue of Liberty",
            "great_pyramid": "Great Pyramid", "india_gate": "India Gate", "colosseum": "Colosseum",
            "astronaut": "Astronaut", "robot": "Robot", "wizard": "Wizard", "detective": "Detective",
            "explorer": "Explorer", "superhero": "Superhero"}
for k, v in PICTURES.items():
    EN[f"picture.{k}"] = v

ACHIEVEMENTS = {
    "first_escape": ("First escape", "Remove your first arrow."),
    "first_level": ("Off we go", "Complete your first level."),
    "levels_25": ("Pathfinder", "Complete 25 campaign levels."),
    "levels_100": ("Navigator", "Complete 100 campaign levels."),
    "levels_200": ("Grand Canvas", "Complete all 200 campaign levels."),
    "perfect_10": ("Flawless", "Get 10 perfect clears."),
    "stars_150": ("Star collector", "Earn 150 stars."),
    "arrows_1000": ("Arrow storm", "Remove 1,000 arrows."),
    "daily_7": ("Weekly ritual", "Reach a 7-day daily streak."),
    "daily_30": ("Daily devotee", "Complete 30 daily challenges."),
    "pictures_5": ("Gallery opening", "Collect 5 pictures."),
    "pictures_25": ("Curator", "Collect all 25 pictures."),
    "combo_10": ("In the flow", "Reach a 10x combo."),
}
for k, (name, desc) in ACHIEVEMENTS.items():
    EN[f"achievement.{k}.name"] = name
    EN[f"achievement.{k}.desc"] = desc

# Hindi scaffold: the structure is ready but the language stays hidden (fontReady=false) until a Devanagari TMP font
# asset is bundled and a native speaker has reviewed every string. Missing keys fall back to English.
HI = {
    "home.continue": "जारी रखें", "home.journey": "क्लासिक यात्रा", "home.daily": "दैनिक चुनौती",
    "home.pictures": "चित्र पहेलियाँ", "pause.title": "रुका हुआ", "pause.resume": "फिर से शुरू करें",
    "settings.title": "सेटिंग्स", "common.cancel": "रद्द करें",
}


def write(lang, display, font_ready, table):
    os.makedirs(ROOT, exist_ok=True)
    data = {"language": lang, "displayName": display, "fontReady": font_ready,
            "entries": [{"k": k, "v": v} for k, v in sorted(table.items())]}
    with open(os.path.join(ROOT, f"{lang}.json"), "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
    print(lang, len(table), "strings")


if __name__ == "__main__":
    write("en", "English", True, EN)
    write("hi", "Hindi", False, HI)

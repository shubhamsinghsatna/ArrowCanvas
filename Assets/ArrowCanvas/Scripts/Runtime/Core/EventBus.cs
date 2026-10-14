using System;
using System.Collections.Generic;

namespace ArrowCanvas.Core
{
    /// <summary>Minimal typed publish/subscribe bus used to decouple gameplay, progression and UI.</summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();

        public void Subscribe<T>(Action<T> handler)
        {
            _handlers.TryGetValue(typeof(T), out var existing);
            _handlers[typeof(T)] = Delegate.Combine(existing, handler);
        }

        public void Unsubscribe<T>(Action<T> handler)
        {
            if (!_handlers.TryGetValue(typeof(T), out var existing)) return;
            var next = Delegate.Remove(existing, handler);
            if (next == null) _handlers.Remove(typeof(T));
            else _handlers[typeof(T)] = next;
        }

        public void Publish<T>(T evt)
        {
            if (_handlers.TryGetValue(typeof(T), out var d)) (d as Action<T>)?.Invoke(evt);
        }
    }

    public struct CoinsChangedEvent { public int Coins; public int Delta; }
    public struct HintsChangedEvent { public int FreeHints; }
    public struct ThemeChangedEvent { public string ThemeId; }
    public struct SettingsChangedEvent { }
    public struct LanguageChangedEvent { public string Language; }
    public struct AchievementUnlockedEvent { public string Id; }
    public struct ProgressChangedEvent { }
    public struct ToastEvent { public string Message; }
}

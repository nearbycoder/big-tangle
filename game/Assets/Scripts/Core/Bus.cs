using System;
using UnityEngine;

namespace BigTangle
{
    public enum Speaker
    {
        Dot,
        Hank,
        Worsted,
        Waitress,
        None,
    }

    /// <summary>Everything that happens, for everybody who wants to know. Subscribe in OnEnable, unsubscribe in OnDisable.</summary>
    public static class Bus
    {
        /// <summary>The player (or a helper) did something. Chores, ribbons and the tutorial listen to this.</summary>
        public static event Action<Deed, string, float> OnDid;

        /// <summary>Money moved: amount (negative when spent), reason ("Wool", "Chore"...), and where in the world, if anywhere.</summary>
        public static event Action<float, string, Vector3?> OnMoney;

        /// <summary>Big banner: title, second line.</summary>
        public static event Action<string, string> OnBanner;

        /// <summary>Small note at the side.</summary>
        public static event Action<string> OnNote;

        /// <summary>Somebody talks.</summary>
        public static event Action<Speaker, string> OnSay;
        public static event Action<ChoreDef> OnChoreStart,
            OnChoreDone;
        public static event Action OnChoreProgress;

        /// <summary>A place or a shelf of the shop opened: "barn", "hank", "shelf_2"...</summary>
        public static event Action<string> OnUnlock;
        public static event Action<ItemDef> OnBought;
        public static event Action<string> OnPerk,
            OnRibbon,
            OnPostcard;
        public static event Action<CurioDef, bool> OnCurioSold;
        public static event Action OnDayStart,
            OnDayEnd,
            OnDusk;
        public static event Action<bool> OnSnapback;

        /// <summary>Run counter: steps so far (0 = over), multiplier.</summary>
        public static event Action<int, float> OnRun;

        /// <summary>The basket changed: balls gained (or lost).</summary>
        public static event Action<int> OnBasket;
        public static event Action<float> OnShake;

        public static void Did(Deed deed, string detail = null, float amount = 1) => OnDid?.Invoke(deed, detail, amount);

        public static void Money(float amount, string reason, Vector3? at = null) => OnMoney?.Invoke(amount, reason, at);

        public static void Banner(string title, string line = null) => OnBanner?.Invoke(title, line);

        public static void Note(string text) => OnNote?.Invoke(text);

        public static void Say(Speaker who, string text)
        {
            if (string.IsNullOrEmpty(text) || Game.Hush)
                return;
            try
            {
                OnSay?.Invoke(who, text);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        } // words never stop the day

        public static void ChoreStart(ChoreDef c) => OnChoreStart?.Invoke(c);

        public static void ChoreDone(ChoreDef c) => OnChoreDone?.Invoke(c);

        public static void ChoreProgress() => OnChoreProgress?.Invoke();

        public static void Unlock(string id) => OnUnlock?.Invoke(id);

        public static void Bought(ItemDef i) => OnBought?.Invoke(i);

        public static void Perk(string id) => OnPerk?.Invoke(id);

        public static void Ribbon(string id) => OnRibbon?.Invoke(id);

        public static void Postcard(string id) => OnPostcard?.Invoke(id);

        public static void CurioSold(CurioDef c, bool first) => OnCurioSold?.Invoke(c, first);

        public static void DayStart() => OnDayStart?.Invoke();

        public static void DayEnd() => OnDayEnd?.Invoke();

        public static void Dusk() => OnDusk?.Invoke();

        public static void Snapback(bool start) => OnSnapback?.Invoke(start);

        public static void Run(int steps, float multiplier) => OnRun?.Invoke(steps, multiplier);

        public static void Basket(int change) => OnBasket?.Invoke(change);

        public static void Shake(float amount) => OnShake?.Invoke(amount);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            OnDid = null;
            OnMoney = null;
            OnBanner = null;
            OnNote = null;
            OnSay = null;
            OnChoreStart = OnChoreDone = null;
            OnChoreProgress = null;
            OnUnlock = null;
            OnBought = null;
            OnPerk = OnRibbon = OnPostcard = null;
            OnCurioSold = null;
            OnDayStart = OnDayEnd = OnDusk = null;
            OnSnapback = null;
            OnRun = null;
            OnBasket = null;
            OnShake = null;
        }
    }
}

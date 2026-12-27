using System.Collections.Generic;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>
    /// The trial's clock (see BandOrders): stopped on the map while the player gives the hero and the band their orders, then run a minute at a time
    /// till someone's done, or needs the player.
    /// </summary>
    public partial class BuskingSession
    {
        bool _running;
        public bool OrdersOn => Career.BandOrders && Career.Band.Count > 0;
        /// <summary>The clock's going, and everyone with it.</summary>
        public bool Running => _running && CurrentPhase == Phase.Map;

        // The hero's orders: somewhere to go, and then maybe a rest there.
        int? _heroGoTo;
        bool _heroByTrain;
        int _heroRestLeft;
        const int HeroRestMinutes = 60;

        public bool HeroHasOrder => _heroGoTo != null || _heroRestLeft > 0;
        public bool HeroRests => _heroRestLeft > 0;
        public int HeroDestination => _heroGoTo ?? (Career.HeroWalk.On ? Career.HeroWalk.To : Career.Location);
        public bool HeroByTrain => _heroByTrain;
        public bool ControlledOnTheRoad => Controlled != null ? Controlled.OnTheRoad : Career.HeroWalk.On;

        /// <summary>Send someone (null: the hero) to a place. What they do there is theirs to be told next.</summary>
        public void OrderGo(BandMember who, int place, bool train)
        {
            if (who != null)
            {
                who.Give(new BandOrder { Place = place, ByTrain = train });
                return;
            }
            _heroGoTo = place;
            _heroByTrain = train;
            _heroRestLeft = 0;
        }

        /// <summary>Something to do wherever they're going, or where they are. Practising the same thing again adds another point.</summary>
        public void OrderDo(BandMember who, BandTask task, HeroAttribute attribute = default)
        {
            if (who == null)
            {
                _heroRestLeft = task == BandTask.Rest ? HeroRestMinutes : 0;
                return;
            }
            bool more = task == BandTask.Practise && who.Order.Given && who.Order.Task == task && who.Order.Attribute == attribute;
            who.Give(new BandOrder
            {
                Place = who.Destination, ByTrain = who.Order.Given && who.Order.ByTrain, Task = task, Attribute = attribute,
                Points = task == BandTask.Practise ? Mathf.Min(who.Points, more ? who.Order.Points + 1 : 1) : 0,
            });
        }

        public void CancelOrder(BandMember who)
        {
            if (who != null) who.CancelOrder();
            else
            {
                _heroGoTo = null;
                _heroRestLeft = 0;
            }
        }

        public void Play()
        {
            if (!OrdersOn || CurrentPhase != Phase.Map) return;
            Career.OrderNews.Clear();
            _needs.Clear();
            foreach (var m in Career.Band) _needs[m] = NeedsOf(m);
            _heroNeeds = HeroNeeds();
            _running = true;
        }

        public void Pause() => _running = false;

        /// <summary>A new game, or a loaded one.</summary>
        void ForgetOrders()
        {
            Pause();
            CancelOrder(null);
        }

        /// <summary>One minute of everybody's day. Stops the clock if there's anything to tell the player.</summary>
        public void RunMinute()
        {
            if (!Running) return;
            int now = GameClock.Minutes;
            if (!Career.HeroWalk.On && _heroGoTo == Career.Location) _heroGoTo = null;
            if (!Career.HeroWalk.On && _heroGoTo != null)
            {
                Career.HeroLeaves();
                Career.HeroWalk = Core.Walk.Start(Career.Location, _heroGoTo.Value, _heroByTrain, now, PayHeroFare);
            }
            bool resting = !Career.HeroWalk.On && _heroRestLeft > 0;
            GameClock.Advance(1, resting);
            if (Career.HeroWalk.On && now + 1 >= Career.HeroWalk.ArrivesAt) HeroArrives();
            if (resting)
            {
                Career.Energy = Mathf.Min(Career.MaxEnergy, Career.Energy + Career.RestEnergyHere / HeroRestMinutes);
                if (--_heroRestLeft == 0)
                {
                    Career.ChangeHealth(Career.HealthPerRest * (Career.Location == Career.Home ? 1f : 0.5f));
                    Career.OrderNews.Add((null, "has had a rest"));
                }
            }
            DropExpiredPermits();
            if (GameClock.Minute == 0) RefreshTimeOfDay();
            LookForNeeds();
            if (Career.OrderNews.Count > 0 || Career.BandNews.Count > 0 || Career.Retired) StopForNews();
        }

        static bool PayHeroFare(int fare)
        {
            if (Career.Cash < fare) return false;
            Career.Cash -= fare;
            return true;
        }

        void HeroArrives()
        {
            var walk = Career.HeroWalk;
            Career.Energy = Mathf.Max(0f, Career.Energy - Career.WalkEnergyCost(walk.OnFoot));
            Career.GetHungry(Career.WalkHunger(walk.OnFoot));
            Career.Location = walk.To; // (which ends the walk, and brings along whoever's with them)
            if (walk.To >= 0 && walk.To < Venue.All.Length) Career.VenueIndex = walk.To;
            if (_heroGoTo != null && _heroGoTo != walk.To) return; // told to go somewhere else on the way: straight on
            _heroGoTo = null;
            if (_heroRestLeft == 0) Career.OrderNews.Add((null, $"is at {Career.PlaceName(walk.To)}"));
        }

        void StopForNews()
        {
            Pause();
            RefreshTimeOfDay();
            // Whoever it's about is the one the player's most likely to want next.
            if (Career.OrderNews.Count > 0) Control(Career.OrderNews[0].who);
        }

        // ---- Needing the player: when it starts, not for as long as it lasts ----

        [System.Flags] enum Need { None = 0, Food = 1, Energy = 2, Starving = 4, Exhausted = 8, Ill = 16, Sleep = 32 }
        readonly Dictionary<BandMember, Need> _needs = new Dictionary<BandMember, Need>();
        Need _heroNeeds;

        static Need NeedsOf(BandMember m)
        {
            var needs = (m.Hungry ? Need.Food : 0) | (m.LowEnergy ? Need.Energy : 0) | (m.Energy < Career.MinGigEnergy ? Need.Exhausted : 0);
            // Someone who's seeing to it doesn't need telling.
            if (m.LooksAfterThemself) needs = 0;
            if (m.Doing == BandTask.Rest) needs &= ~(Need.Energy | Need.Exhausted);
            if (m.Doing == BandTask.Eat) needs &= ~Need.Food;
            return needs | (m.Starving ? Need.Starving : 0) | (m.TooIll ? Need.Ill : 0);
        }

        static Need HeroNeeds() => (Career.Hungry ? Need.Food : 0) | (Career.LowEnergy ? Need.Energy : 0) | (Career.Starving ? Need.Starving : 0) |
            (Career.Energy < Career.MinGigEnergy ? Need.Exhausted : 0) | (Career.TooIll ? Need.Ill : 0) | (Career.Sleepiness >= Career.GrumpyFrom ? Need.Sleep : 0);

        static string NeedText(Need need) => (need & Need.Ill) != 0 ? "is too ill to play" : (need & Need.Starving) != 0 ? "is starving"
            : (need & Need.Exhausted) != 0 ? "is too tired to play" : (need & Need.Food) != 0 ? "is hungry" : (need & Need.Energy) != 0 ? "is low on energy" : "needs some sleep";

        void LookForNeeds()
        {
            foreach (var m in Career.Band)
            {
                var needs = NeedsOf(m);
                _needs.TryGetValue(m, out var before);
                if ((needs & ~before) != 0) Career.OrderNews.Add((m, NeedText(needs & ~before)));
                _needs[m] = needs;
            }
            var hero = HeroNeeds();
            if ((hero & ~_heroNeeds) != 0) Career.OrderNews.Add((null, NeedText(hero & ~_heroNeeds)));
            _heroNeeds = hero;
            // A permit's no good if the time to set off for it slips by.
            if (Career.HeroWalk.On || _heroGoTo != null) return;
            foreach (var p in Career.Permits)
                if (p.StartMinutes - TravelTo(p.VenueIndex) == GameClock.Minutes)
                    Career.OrderNews.Add((null, p.VenueIndex == Career.Location ? "has a permit that starts now" : $"should set off for {NameOf(p.VenueIndex)}: the permit starts at {GameClock.Format(p.StartMinutes % GameClock.MinutesPerDay)}"));
        }
    }
}

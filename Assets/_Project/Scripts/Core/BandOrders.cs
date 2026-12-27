using System;
using System.Collections.Generic;
using MusicWorld.Music;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>Something to do in one place. None: just be there.</summary>
    public enum BandTask { None, Wait, Rest, Eat, Practise }

    /// <summary>What a member does when nobody's told them anything: their habit.</summary>
    public enum BandRoutine { WithHero, PractiseThenRest, RestAndEat }

    /// <summary>A journey across the town in progress. Its times are in absolute game minutes.</summary>
    [Serializable]
    public struct Walk
    {
        public bool On, ByTrain;
        public int From, To, LeftAt, ArrivesAt;
        /// <summary>Minutes of it on foot: only those are tiring.</summary>
        public int OnFoot;

        /// <summary>Sets off at this minute; by train if asked, there's a line worth taking and pay takes the fare.</summary>
        public static Walk Start(int from, int to, bool train, int now, Func<int, bool> pay)
        {
            var trip = train ? Rail.BestTrip(from, to) : null;
            bool ride = trip != null && pay(trip.Fare);
            int minutes = ride ? trip.Minutes : TownMap.TravelMinutes(from, to, now - GameClock.Minutes);
            return new Walk { On = true, ByTrain = ride, From = from, To = to, LeftAt = now, ArrivesAt = now + minutes, OnFoot = ride ? trip.WalkMinutes : minutes };
        }
    }

    /// <summary>What the player has told a member to do: go somewhere, and do something there.</summary>
    [Serializable]
    public struct BandOrder
    {
        public bool Given, ByTrain;
        public int Place;
        public BandTask Task;
        /// <summary>Practising: which attribute, and how many points to put in.</summary>
        public HeroAttribute Attribute;
        public int Points;
    }

    /// <summary>
    /// A TRIAL: pause and give orders, with routines. The town's clock is stopped while the player tells the hero and each of the band where to go and
    /// what to do; then it runs, and everybody gets on with it at once (see BuskingSession.Orders). A member with no orders follows their routine.
    /// They act whenever game time passes, whatever it is that passes it. Career.BandOrders switches all of it off.
    /// </summary>
    public sealed partial class BandMember
    {
        public BandOrder Order;
        public Walk Walk;
        public BandRoutine Routine;
        /// <summary>What they're busy with where they are, and when it's done (resting: when they're rested).</summary>
        public BandTask Doing;
        public int DoneAt;
        /// <summary>Putting a point into this one.</summary>
        public HeroAttribute Practising;
        /// <summary>Called over for a set: they stay with the hero, whatever their routine, till it's been played or the hero moves on.</summary>
        public bool Called;

        /// <summary>Minutes for lunch when it's bought out in town.</summary>
        const int LunchMinutes = 30;
        /// <summary>Those whose routine it is eat before they're properly hungry.</summary>
        const float EatsBelow = 60f;

        /// <summary>They have something to do of their own, so they don't follow the hero away.</summary>
        public bool StaysBehind => Order.Given || (Routine != BandRoutine.WithHero && !Called);
        /// <summary>They see to their own food and rest.</summary>
        public bool LooksAfterThemself => Routine != BandRoutine.WithHero && !Called && !Order.Given;
        /// <summary>Between places, by themself or with the hero.</summary>
        public bool OnTheRoad => Walk.On || (!Away && Career.HeroWalk.On);
        /// <summary>Where they'll be once they've got to wherever they're going.</summary>
        public int Destination => Order.Given ? Order.Place : Walk.On ? Walk.To : !Away && Career.HeroWalk.On ? Career.HeroWalk.To : Location;

        /// <summary>A new order takes the place of the last one. Someone on the road gets to where they're going first.</summary>
        public void Give(BandOrder order)
        {
            order.Given = true;
            Order = order;
            Doing = BandTask.None;
            Called = false;
        }

        public void CancelOrder()
        {
            Order = default;
            Doing = BandTask.None;
        }

        /// <summary>Drops everything, and is with the hero.</summary>
        public void BackWithHero()
        {
            CancelOrder();
            Walk = default;
            Away = Called = false;
        }

        /// <summary>The attribute they'd put a point into: their own instrument's, till that's mastered; then their weakest.</summary>
        public HeroAttribute? NextToPractise
        {
            get
            {
                var own = AttributeDef.For(Instrument).Id;
                if (Attribute(own) < Career.MaxAttribute) return own;
                HeroAttribute? weakest = null;
                foreach (var def in AttributeDef.General)
                    if (Attribute(def.Id) < Career.MaxAttribute && (weakest == null || Attribute(def.Id) < Attribute(weakest.Value))) weakest = def.Id;
                return weakest;
            }
        }

        bool CanStartPractice => Points > 0 && !TooTiredToPractise;

        /// <summary>At the start of a minute: if they're free, they start on the next thing.</summary>
        public void Decide(int now)
        {
            if (OnStage || OnTheRoad || Doing != BandTask.None) return;
            if (!Order.Given)
            {
                FollowRoutine(now);
                return;
            }
            if (Order.Place != Location) SetOff(Order.Place, Order.ByTrain, now);
            else if (Order.Task == BandTask.None) Done($"is at {Career.PlaceName(Location)}");
            else Begin(Order.Task, Order.Attribute, now);
        }

        void FollowRoutine(int now)
        {
            if (Routine == BandRoutine.WithHero || Called)
            {
                int hero = Career.HeroWalk.On ? Career.HeroWalk.To : Career.Location;
                if (!Away) return;
                if (AwayAt != hero) SetOff(hero, false, now);
                else if (!Career.HeroWalk.On) Away = false;
                return;
            }
            if (Location != Career.Home) SetOff(Career.Home, false, now);
            else if (Routine == BandRoutine.RestAndEat ? Fullness < EatsBelow : Hungry) Begin(BandTask.Eat, default, now);
            else if (Routine == BandRoutine.PractiseThenRest && CanStartPractice && NextToPractise != null) Begin(BandTask.Practise, NextToPractise.Value, now);
            else if (Energy < Career.MaxEnergy - 1f) Begin(BandTask.Rest, default, now);
        }

        void SetOff(int place, bool train, int now)
        {
            Walk = Walk.Start(Location, place, train, now, fare => Career.PayFare(this, fare));
            AwayAt = Walk.From;
            Away = true;
        }

        void Begin(BandTask task, HeroAttribute attribute, int now)
        {
            if (task == BandTask.Practise)
            {
                if (!CanStartPractice || Attribute(attribute) >= Career.MaxAttribute)
                {
                    Done(Points <= 0 ? "has no points left to practise with" : TooTiredToPractise ? "is too tired to practise" : "has mastered that");
                    return;
                }
                Practising = attribute;
                DoneAt = now + Career.MinutesPerAttributePoint;
            }
            else if (task == BandTask.Eat)
            {
                // At home there's a hot meal for the band, as when the hero cooks; out in town they buy their lunch.
                if (Location == Career.Home)
                {
                    Eat(Career.HotMeal);
                    DoneAt = now + Career.HotMeal.Minutes;
                }
                else if (Career.BuyLunch(this)) DoneAt = now + LunchMinutes;
                else
                {
                    Done(Fullness >= Career.MaxFullness ? "isn't hungry" : "can't afford lunch");
                    return;
                }
            }
            Doing = task;
        }

        /// <summary>At the end of a minute: they've got there, or finished what they were doing.</summary>
        public void Settle(int now)
        {
            if (OnStage) return;
            if (Walk.On)
            {
                if (now < Walk.ArrivesAt) return;
                Walked(Walk.OnFoot);
                AwayAt = Walk.To;
                Away = Walk.To != Career.Location || Career.HeroWalk.On;
                Walk = default;
                if (Order.Given && Order.Place == Location && Order.Task == BandTask.None) Done($"is at {Career.PlaceName(Location)}");
                return;
            }
            bool over = Doing == BandTask.Rest ? Energy >= Career.MaxEnergy - 0.5f : (Doing == BandTask.Eat || Doing == BandTask.Practise) && now >= DoneAt;
            if (!over) return;
            var did = Doing;
            Doing = BandTask.None;
            if (did == BandTask.Eat && Location == Career.Home) Enjoyed(Career.HotMeal);
            if (did == BandTask.Practise) Practise(Practising);
            if (!Order.Given) return;
            if (did == BandTask.Practise && --Order.Points > 0) return; // on to the next point
            Done(did == BandTask.Rest ? "is rested" : did == BandTask.Eat ? "has eaten"
                : $"has practised: {AttributeDef.For(Practising).Name.ToLowerInvariant()} is {Attribute(Practising)} now");
        }

        /// <summary>That's their order seen to, and the player's told how it went.</summary>
        void Done(string how)
        {
            CancelOrder();
            Career.OrderNews.Add((this, how));
        }

        /// <summary>What walking for this long takes out of them.</summary>
        public void Walked(int minutes)
        {
            ChangeEnergy(-Career.WalkEnergyPerHour * minutes / 60f * SleepyDrain);
            GetHungry(Career.WalkHunger(minutes));
        }
    }

    public static partial class Career
    {
        /// <summary>The trial's switch: with it off, the map works as it did before, one journey at a time and no routines.</summary>
        public static bool BandOrders = true;

        /// <summary>The hero's own journey, while the clock is run on the map.</summary>
        public static Walk HeroWalk;

        /// <summary>What's happened since the clock was last started: who (null: the hero) and what, to follow their name.</summary>
        public static readonly List<(BandMember who, string what)> OrderNews = new List<(BandMember, string)>();

        public static string PlaceName(int place) => place == Home ? "home" : BuskingSession.NameOf(place);

        /// <summary>The hero's leaving where they are: whoever has something of their own to do stays.</summary>
        public static void HeroLeaves()
        {
            foreach (var m in Band)
            {
                m.Called = false;
                if (m.Away || !m.StaysBehind) continue;
                m.AwayAt = _location;
                m.Away = true;
            }
        }

        /// <summary>A stretch of time as each of the band spends it: along with the hero, or a minute at a time if they've something of their own to do.</summary>
        static void BandActs(int from, int to, bool resting)
        {
            bool set = Band.Exists(b => b.OnStage);
            foreach (var m in Band)
            {
                if (m.OnStage || (!m.Away && !m.StaysBehind))
                {
                    m.Awake(from, to, resting || (!m.OnStage && set));
                    continue;
                }
                for (int now = from; now < to; now++)
                {
                    m.Decide(now);
                    bool atRest = !m.Walk.On && m.Doing != BandTask.Practise &&
                        (m.Doing == BandTask.Rest || m.Doing == BandTask.Eat || (m.Away ? m.AwayAt == Home : resting) || set);
                    m.Awake(now, now + 1, atRest, m.Doing == BandTask.Practise);
                    m.Settle(now + 1);
                }
            }
        }
    }
}

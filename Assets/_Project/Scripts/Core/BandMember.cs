using System;
using System.Collections.Generic;
using MusicWorld.Music;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>
    /// A musician who has answered an ad, or joined the band. They have the hero's own meters, attributes, levels and
    /// skills, and all of them follow the hero's rules (the numbers are the ones in Career). They eat when the hero eats at
    /// home, and rest and sleep when the hero does; in between, their time's their own, and they get some energy back.
    /// </summary>
    [Serializable]
    public sealed partial class BandMember
    {
        public string Name;
        public int Gender, Age, Seed;
        public Instrument Instrument;
        /// <summary>When they answer the ad (absolute game minutes).</summary>
        public int AnswersAt;
        /// <summary>The player has seen their answer.</summary>
        public bool Seen;

        // Saved by number, like the hero's. A level of 0 is a save from before members had any of this: Ready() fills it in.
        public int Level;
        public float Xp;
        public int Points;
        public List<int> Attributes = new List<int>();
        public List<float> Skills = new List<float>();
        /// <summary>Only in a save from before attributes: how good they were at their instrument.</summary>
        public int Skill;

        public float Energy, Fullness, SleepPressure, Happiness, Health, Inspiration;
        public bool Grumpy;
        /// <summary>The first day not yet checked for a set, and the last day they played one.</summary>
        public int InspirationDay, LastSetDay;

        /// <summary>Their own money, in pence (saved as a whole number). Their cut goes in, and they pay their own way out of it.</summary>
        public int Pence;
        public decimal Cash => Pence / 100m;

        /// <summary>Their share of the tips, in percent.</summary>
        public int CutPercent;
        /// <summary>The player has told them to sit sets out.</summary>
        public bool SitsOut;
        /// <summary>Sent somewhere by themself: they stay there till they're sent back or the hero turns up. The rest of the time they're
        /// with the hero, wherever that is.</summary>
        public bool Away;
        public int AwayAt;
        /// <summary>Where they are: a venue, home or a building, as the hero's.</summary>
        public int Location => Away ? AwayAt : Career.Location;

        /// <summary>When they started feeling low (absolute game minutes), or -1.</summary>
        public int LowSince;

        /// <summary>Playing a set right now.</summary>
        [NonSerialized] public bool OnStage;

        public string FirstName => Name.Split(' ')[0];

        /// <summary>A musician as they are when they first turn up: fresh, with nothing learned yet.</summary>
        public void StartFresh()
        {
            Level = 1;
            Xp = 0f;
            Points = 0;
            Attributes.Clear();
            Skills.Clear();
            FillIn();
            Energy = Career.MaxEnergy;
            Fullness = Career.MaxFullness;
            SleepPressure = 0f;
            Happiness = Career.StartingHappiness;
            Health = Career.MaxHealth;
            Inspiration = Career.StartingInspiration;
            Grumpy = SitsOut = false;
            Routine = BandRoutine.WithHero;
            BackWithHero();
            Pence = 0;
            InspirationDay = GameClock.DayIndex;
            LastSetDay = -1;
            CutPercent = Career.FairCut;
            LowSince = -1;
        }

        /// <summary>They've joined: fresh and rested, however long their answer was up.</summary>
        public void StartToday()
        {
            InspirationDay = GameClock.DayIndex;
            LastSetDay = -1;
        }

        /// <summary>Anything added to the game since they were saved starts at the beginning.</summary>
        void FillIn()
        {
            while (Attributes.Count < Enum.GetValues(typeof(HeroAttribute)).Length) Attributes.Add(Career.StartingAttribute);
            while (Skills.Count < Enum.GetValues(typeof(HeroSkill)).Length) Skills.Add(Career.StartingSkill);
        }

        /// <summary>After loading.</summary>
        public void Ready()
        {
            if (Level > 0)
            {
                FillIn();
                return;
            }
            int skill = Mathf.Clamp(Skill, Career.StartingAttribute, Career.MaxAttribute);
            StartFresh();
            Attributes[(int)AttributeDef.For(Instrument).Id] = skill;
            Level = 1 + Mathf.CeilToInt((skill - Career.StartingAttribute) / (float)Career.PointsPerLevel);
        }

        // ---- Attributes, levels and skills ----

        public int Attribute(HeroAttribute id) => Attributes[(int)id];
        public int InstrumentAttribute => Attribute(AttributeDef.For(Instrument).Id);

        /// <summary>The attributes that do something for them: the general ones, and their own instrument's.</summary>
        public static bool Uses(AttributeDef def, Instrument instrument) => def.Plays == null || def.Plays == instrument;

        /// <summary>Adds experience, on the hero's own scale. Returns how many levels they went up.</summary>
        public int AddXp(float xp)
        {
            int before = Level;
            Xp += xp;
            while (Level < Career.MaxMemberLevel && Xp >= Career.HeroXpToNext(Level))
            {
                Xp -= Career.HeroXpToNext(Level);
                Level++;
                Points += Career.PointsPerLevel;
            }
            if (Level >= Career.MaxMemberLevel) Xp = 0f;
            return Level - before;
        }

        /// <summary>Experience for a note that lands: as the hero's, more for slow notes and less for quick players.</summary>
        public float XpPerHit => Instruments.IntervalOf(Instrument) /
            (Career.RhythmSpeedAt(Attribute(HeroAttribute.Rhythm)) * Career.InstrumentPlayingAt(InstrumentAttribute));

        public bool TooTiredToPractise => LowEnergy;

        /// <summary>Puts a point into an attribute. They practise in their own time, so it takes their energy but none of the hero's day.</summary>
        public bool Practise(HeroAttribute id)
        {
            if (Points <= 0 || TooTiredToPractise || Attribute(id) >= Career.MaxAttribute || !Uses(AttributeDef.For(id), Instrument)) return false;
            Points--;
            Attributes[(int)id]++;
            Energy = Mathf.Max(0f, Energy - PractiseEnergy);
            return true;
        }

        public float PractiseEnergy => Career.AttributePracticeEnergyHome * SleepyDrain;

        public float SkillValue(HeroSkill id) => Skills[(int)id];
        public bool HasSkill(HeroSkillDef def) => def.Instrument == Instrument && Level >= def.Level;
        /// <summary>Used once: a little better at it.</summary>
        public void ImproveSkill(HeroSkill id) => Skills[(int)id] += Career.SkillGainAt(SkillValue(id));

        // ---- How they're doing ----

        public bool LowEnergy => Energy < Career.TiredThreshold;
        public bool Hungry => Fullness < Career.HungryThreshold;
        public bool Starving => Fullness <= 0f;
        public float Sleepiness => Career.SleepinessWith(SleepPressure, GameClock.MinuteOfDay);
        public bool Sleepy => Sleepiness >= Career.GrumpyFrom;
        public bool FeelingLow => Happiness < Career.LowHappiness;
        public bool InGreatSpirits => Happiness >= Career.HighHappiness;
        public bool Unwell => Health < Career.UnwellHealth;
        public bool TooIll => Health < Career.TooIllHealth;
        public float SleepyDrain => Sleepy ? Career.SleepyDrainFactor : 1f;

        /// <summary>Why they can't play a set, or null if they can (the same things that stop the hero, or being somewhere else).</summary>
        public string WhyCantPlay => Location != Career.Location || Walk.On ? "not here" : TooIll ? "too ill" : Starving ? "starving" : Energy < Career.MinGigEnergy ? "too tired" : null;
        /// <summary>In the next set, if there was one now.</summary>
        public bool PlaysNext => !SitsOut && WhyCantPlay == null;

        /// <summary>1 when rested and fed; lower slows their playing.</summary>
        public float ConditionFactor => (LowEnergy ? Mathf.Lerp(0.7f, 1f, Energy / Career.TiredThreshold) : 1f) *
            (Hungry ? Mathf.Lerp(0.75f, 1f, Fullness / Career.HungryThreshold) : 1f);
        /// <summary>Mood, health and being worn out: on everything they play.</summary>
        public float SpiritFactor => (FeelingLow ? Career.LowPowerFactor : InGreatSpirits ? Career.HappyPowerFactor : 1f) *
            (Unwell ? Career.UnwellPowerFactor : 1f) * (Grumpy ? Career.GrumpyPowerFactor : 1f) *
            (Energy < Career.WornOutBelow ? Mathf.Lerp(Career.WornOutPowerMin, 1f, Energy / Career.WornOutBelow) : 1f);

        /// <summary>How hard they hit, against a new hero's 1.</summary>
        public float Power => Career.BandPlaying * Career.PowerDamageAt(Attribute(HeroAttribute.Power), Instrument) *
            Career.InstrumentPlayingAt(InstrumentAttribute) * SpiritFactor;
        /// <summary>How fast they play, against a new hero's 1.</summary>
        public float Speed => Career.RhythmSpeedAt(Attribute(HeroAttribute.Rhythm)) * Career.InstrumentPlayingAt(InstrumentAttribute) * SpiritFactor * ConditionFactor;
        public float CritChance => Career.CritChanceAt(Attribute(HeroAttribute.Timing)) * SpiritFactor;
        /// <summary>Drums: the chance a hit comes late and does less, as the hero's.</summary>
        public float LateChance => Mathf.Min(0.75f, Career.BeatMissChanceAt(Attribute(HeroAttribute.Timing)) +
            (LowEnergy ? 0.15f + 0.15f * (1f - Energy / Career.TiredThreshold) : 0f) + (Sleepy ? 0.1f : 0f));

        public float SetEnergy => Career.BaseGigEnergyCost * Career.StaminaEnergyAt(Attribute(HeroAttribute.Stamina)) * SleepyDrain;

        // ---- Changing ----

        public void ChangeEnergy(float delta) => Energy = Mathf.Clamp(Energy + delta, 0f, Career.MaxEnergy);
        public void ChangeHappiness(float delta) => Happiness = Mathf.Clamp(Happiness + delta, 0f, Career.MaxHappiness);
        public void ChangeHealth(float delta) => Health = Mathf.Clamp(Health + delta, 0f, Career.MaxHealth);
        public void ChangeInspiration(float delta) => Inspiration = Mathf.Clamp(Inspiration + delta, 0f, Career.MaxInspiration);
        public void GetHungry(float amount, bool asleep = false) =>
            Fullness = Mathf.Clamp(Fullness - amount * (asleep ? 1f : SleepyDrain), 0f, Career.MaxFullness);

        public void Eat(Career.Food food) => Fullness = Mathf.Min(Career.MaxFullness, Fullness + food.Fills);
        public void Enjoyed(Career.Food food)
        {
            ChangeHappiness(food.Hot ? 6f : 2f);
            if (food.Hot) ChangeHealth(Career.HealthPerHotMeal);
        }

        /// <summary>What an hour awake costs them in happiness and in health, as things are.</summary>
        public float HappinessDrop(bool resting = false) => (Hungry ? Career.HungryHappinessDrop : 0f) +
            (LowEnergy && !resting ? Career.TiredHappinessDrop : 0f) + (Grumpy ? Career.GrumpyHappinessDrop : 0f) + (Sleepy ? Career.SleepyHappinessDrop : 0f);
        public float HealthDrop(bool resting = false) => (Starving ? Career.StarvingHealthDrop : Hungry ? Career.HungryHealthDrop : 0f) +
            (LowEnergy && !resting ? Career.TiredHealthDrop : 0f) + (Sleepy ? Career.SleepyHealthDrop : 0f);

        /// <summary>Up to an hour awake (see GameClock.Advance), ending at this minute.</summary>
        /// <param name="busy">They're practising, so they get no energy back.</param>
        public void Awake(int from, int to, bool resting, bool busy = false)
        {
            float hours = (to - from) / 60f;
            GetHungry(Career.HungerPerHour * hours);
            if (!OnStage && !busy) ChangeEnergy((resting ? Career.RestEnergyAt(Location) : Career.SpareTimeEnergy) * hours);
            SleepPressure = Mathf.Min(100f, SleepPressure + Career.PressurePerHourAwake * hours);
            if (to % 60 != 0) return;
            float drop = HappinessDrop(resting);
            if (drop > 0f) ChangeHappiness(-drop);
            else Happiness = Mathf.MoveTowards(Happiness, Career.SettledWithCut(CutPercent), 1f);
            drop = HealthDrop(resting);
            ChangeHealth(drop > 0f ? -drop : 0.5f);
            if (Grumpy) return;
            float over = Mathf.Clamp01((Career.SleepinessWith(SleepPressure, to % GameClock.MinutesPerDay) - Career.GrumpyFrom) / (100f - Career.GrumpyFrom));
            if (over > 0f && UnityEngine.Random.value < Career.GrumpyChancePerHour * over) Grumpy = true;
        }

        public void Sleep(int minutes)
        {
            float hours = minutes / 60f;
            SleepPressure = Mathf.Max(0f, SleepPressure - Career.PressurePerHourAsleep * hours);
            if (minutes >= Career.GrumpyCureSleepMinutes) Grumpy = false;
            ChangeEnergy(Career.SleepEnergyPerHour * hours);
            ChangeHealth(Career.HealthPerHourAsleep * hours);
            GetHungry(Career.NightHunger * hours / 8f, true);
        }

        /// <summary>Each day that ended without them playing costs some inspiration, as it does the hero.</summary>
        public void SettleInspiration()
        {
            for (; InspirationDay < GameClock.DayIndex; InspirationDay++)
                if (LastSetDay != InspirationDay) ChangeInspiration(-Career.NoSetInspiration);
        }
    }
}

using System.Collections.Generic;
using MusicWorld.Music;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>
    /// A write-up in the local paper, filed by a reporter the busker won over. It's printed overnight
    /// and the busker reads it the next morning.
    /// </summary>
    public sealed class NewspaperArticle
    {
        public const string PaperName = "The Daily Strum";

        public int Day;               // the day of the set; the paper comes out the day after
        public string Headline;
        public string Standfirst;     // the line under the headline
        public string Body;
        public string Caption;
        public string Byline;
        /// <summary>The style and venue the story was about: readers who like that style come out to hear it.</summary>
        public Genre Genre;
        public string VenueName;

        /// <summary>How long a story keeps drawing a crowd, in days from the morning it's printed.</summary>
        public const int BuzzDays = 3;
        /// <summary>How strongly the story is drawing people today: 1 the morning it's out, fading to 0 over BuzzDays.</summary>
        public float BuzzOn(int dayIndex)
        {
            int age = dayIndex - (Day + 1);
            return age < 0 || age >= BuzzDays ? 0f : 1f - (float)age / BuzzDays;
        }

        static readonly string[] Weather = { "Bright spells", "Light showers", "Sunny", "Cloudy, mild", "Breezy" };

        /// <summary>The paper's dateline: the morning after the set.</summary>
        public string DateLine
        {
            get
            {
                int day = Day + 1;
                return $"{GameClock.DayNames[day % 7]}, day {day + 1}   ·   {Weather[day % Weather.Length]}   ·   50p";
            }
        }

        static string Pick(string[] options) => options[Random.Range(0, options.Length)];

        static string PartOfDay(int minuteOfDay) =>
            minuteOfDay < 12 * 60 ? "morning" : minuteOfDay < 17 * 60 ? "afternoon" : "evening";

        /// <summary>Writes the story from how the set went.</summary>
        public static NewspaperArticle Write(int day, int startMinuteOfDay, string venue, Genre genre,
            int listeners, int newFans, decimal tips, int lovedIt, string reporterName)
        {
            string name = Career.BuskerName;
            string g = genre.ToString();
            string when = $"{GameClock.DayNames[day % 7]} {PartOfDay(startMinuteOfDay)}";

            var headlines = new List<string>
            {
                $"Busker stops {venue} in its tracks",
                $"{name} strikes a chord at {venue}",
                $"Local talent: who is {name}?",
            };
            if (newFans >= 2) headlines.Add($"{name} wins new fans at {venue}");
            if (lovedIt >= 2) headlines.Add($"{g} sensation at {venue}");
            if (listeners >= 8) headlines.Add($"Crowds gather for {venue}'s new star");

            string standfirst = Pick(new[]
            {
                $"Our reporter went to listen for five minutes and stayed for the whole set.",
                $"An 18-year-old with a guitar is the talk of {venue}.",
                $"Shoppers forgot their shopping as {g.ToLower()} filled the air.",
            });

            var body = new System.Text.StringBuilder();
            body.Append($"{name}, 18, set up at {venue} on {when} with a guitar, an open case and a set of {g.ToLower()} songs. ");
            body.Append(listeners == 0 ? "The crowd was slow to gather, but this reporter couldn't walk past"
                : listeners == 1 ? "One passer-by stopped to listen" : $"{listeners} passers-by stopped to listen");
            body.Append(tips > 0 ? $", and the case filled up with {Money.Text(tips)} in tips. " : ". ");
            if (newFans > 0)
                body.Append(newFans == 1 ? "One listener walked away a confirmed fan. " : $"{newFans} listeners walked away confirmed fans. ");
            body.Append(Pick(new[]
            {
                "\"I only stopped for a minute,\" said one shopper. \"Then I missed my bus.\" ",
                "\"You don't hear that every day,\" said a man walking his dog. ",
                "\"Better than the radio,\" said one woman on her lunch break. ",
            }));
            body.Append(Pick(new[]
            {
                $"This paper predicts big things. Look out for {name} around town.",
                $"If you hear {g.ToLower()} drifting down the street this week, follow it.",
                $"{name} says {(Career.BuskerGender == World.Gender.Female ? "she'll" : "he'll")} be back. We'll be listening.",
            }));

            return new NewspaperArticle
            {
                Day = day,
                Genre = genre,
                VenueName = venue,
                Headline = Pick(headlines.ToArray()),
                Standfirst = standfirst,
                Body = body.ToString(),
                Caption = $"{name} playing {g.ToLower()} at {venue}.",
                Byline = $"By {reporterName}, music reporter",
            };
        }
    }
}

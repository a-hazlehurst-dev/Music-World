using System.Collections.Generic;
using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>A planned train journey: walk to a station, ride, walk from the station at the other end.</summary>
    public sealed class TrainTrip
    {
        public int From, To;            // places (Career location ids)
        public int BoardAt, LeaveAt;    // stations (venue indices)
        public int WalkMinutes;         // walking legs only (these cost energy and extra food)
        public int RideMinutes;         // waiting plus riding
        public int Minutes => WalkMinutes + RideMinutes;
        public int Fare;
        public int Stops;
        public List<int> Line;          // stations ridden through, BoardAt first
    }

    /// <summary>
    /// The railway: the station underpasses are joined by train lines, a second network apart from the
    /// roads. Trains are much quicker than walking and save energy and food, but cost a fare.
    /// </summary>
    public static class Rail
    {
        /// <summary>Minutes on the train per map-width of track (walking is 45).</summary>
        public const float MinutesPerMapWidth = 12f;
        /// <summary>Waiting on the platform before each journey.</summary>
        public const int WaitMinutes = 5;
        public const int BaseFare = 2, FarePerStop = 1;
        /// <summary>Only offer the train when it saves at least this much time over walking.</summary>
        public const int MinSaving = 5;

        static readonly string[] LineNames =
        {
            // Pairs of stations joined by track (by venue name, so venue order doesn't matter).
            "Central Station Underpass", "Old Quarter Underpass",
            "Central Station Underpass", "University Underpass",
            "Central Station Underpass", "Southbank Underpass",
            "University Underpass", "Southbank Underpass",
        };

        static List<(int a, int b)> _tracks;

        /// <summary>Track between stations, as pairs of venue indices.</summary>
        public static List<(int a, int b)> Tracks
        {
            get
            {
                if (_tracks != null) return _tracks;
                _tracks = new List<(int, int)>();
                for (int i = 0; i + 1 < LineNames.Length; i += 2)
                {
                    int a = IndexOf(LineNames[i]), b = IndexOf(LineNames[i + 1]);
                    if (a >= 0 && b >= 0) _tracks.Add((a, b));
                }
                return _tracks;
            }
        }

        static int IndexOf(string name)
        {
            for (int i = 0; i < Venue.All.Length; i++) if (Venue.All[i].Name == name) return i;
            return -1;
        }

        public static bool IsStation(int place) =>
            place >= 0 && place < Venue.All.Length && Venue.All[place].Theme == VenueTheme.StationUnderpass;

        static int TrackMinutes(int a, int b) =>
            Mathf.Max(3, Mathf.RoundToInt(TownMap.Distance(Venue.All[a].MapPosition, Venue.All[b].MapPosition) * MinutesPerMapWidth));

        /// <summary>The quickest line between two stations: the stations passed through and the riding minutes.</summary>
        public static List<int> Line(int from, int to, out int minutes)
        {
            var dist = new Dictionary<int, int> { [from] = 0 };
            var prev = new Dictionary<int, int>();
            var open = new List<int> { from };
            while (open.Count > 0)
            {
                open.Sort((x, y) => dist[x].CompareTo(dist[y]));
                int u = open[0];
                open.RemoveAt(0);
                if (u == to) break;
                foreach (var (a, b) in Tracks)
                {
                    int v = a == u ? b : b == u ? a : -1;
                    if (v < 0) continue;
                    int d = dist[u] + TrackMinutes(u, v);
                    if (!dist.ContainsKey(v) || d < dist[v]) { dist[v] = d; prev[v] = u; if (!open.Contains(v)) open.Add(v); }
                }
            }
            minutes = dist.TryGetValue(to, out int m) ? m : -1;
            if (minutes < 0) return null;
            var line = new List<int>();
            for (int at = to; ; at = prev[at]) { line.Add(at); if (at == from) break; }
            line.Reverse();
            return line;
        }

        /// <summary>The best train journey from one place to another, or null if walking is as quick.</summary>
        public static TrainTrip BestTrip(int from, int to)
        {
            if (from == to) return null;
            int walkOnly = TownMap.TravelMinutes(from, to);
            TrainTrip best = null;
            for (int a = 0; a < Venue.All.Length; a++)
            {
                if (!IsStation(a)) continue;
                for (int b = 0; b < Venue.All.Length; b++)
                {
                    if (!IsStation(b) || a == b) continue;
                    var line = Line(a, b, out int ride);
                    if (line == null) continue;
                    // (The walk at the far end starts when the train gets there: the drawbridge may be up by then, or down again.)
                    int toStation = TownMap.TravelMinutes(from, a);
                    int walk = toStation + TownMap.TravelMinutes(b, to, toStation + WaitMinutes + ride);
                    int total = walk + WaitMinutes + ride;
                    if (best == null || total < best.Minutes)
                        best = new TrainTrip
                        {
                            From = from, To = to, BoardAt = a, LeaveAt = b, WalkMinutes = walk, RideMinutes = WaitMinutes + ride,
                            Stops = line.Count - 1, Fare = BaseFare + FarePerStop * (line.Count - 1), Line = line,
                        };
                }
            }
            return best != null && best.Minutes <= walkOnly - MinSaving ? best : null;
        }
    }
}

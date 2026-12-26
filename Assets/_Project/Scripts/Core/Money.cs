using System.Globalization;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>Cash and tips are kept to the penny (as decimals, so they always add up). Prices, wages and fines are whole pounds.</summary>
    public static class Money
    {
        /// <summary>How far a tip strays from its average, either way.</summary>
        const float TipSpread = 0.2f;

        /// <summary>Pounds and pence, whatever the computer's language: 12.5 is "£12.50".</summary>
        public static string Text(decimal pounds) => "£" + pounds.ToString("0.00", CultureInfo.InvariantCulture);

        /// <summary>A handful of change worth about this many pounds, to the nearest 5p.</summary>
        public static decimal Tip(float pounds) =>
            Mathf.Max(1, Mathf.RoundToInt(pounds * Random.Range(1f - TipSpread, 1f + TipSpread) * 20f)) / 20m;
    }
}

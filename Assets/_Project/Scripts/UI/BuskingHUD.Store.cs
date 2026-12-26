using System.Linq;
using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>The music store's gear: a tab for each instrument.</summary>
    public partial class BuskingHUD
    {
        /// <summary>The tab being looked at (null: just come in, so the hero's own instrument).</summary>
        Instrument? _storeTab;

        static readonly (Instrument instrument, string label, Color color)[] StoreTabs =
        {
            (Instrument.Guitar, "Guitar", Palette.Butter),
            (Instrument.Drums, "Drums", Palette.Teal),
            (Instrument.Bass, "Bass", Palette.Lavender),
            (Instrument.Keyboard, "Keyboard", Palette.Coral),
        };

        /// <summary>The tabs, and under them the gear on the one that's open. Returns the y below.</summary>
        float DrawStoreGear(float x, float y, float w)
        {
            const float tabW = 200f, tabH = 50f, gap = 10f, pad = 14f, cardH = 84f;
            var open = _storeTab ?? Career.Instrument;
            var gear = MusicStore.ShelfFor(open).ToList();
            var body = new Rect(x, y + tabH, w, pad * 2f + Mathf.Ceil(gear.Count / 2f) * (cardH + gap) - gap);

            for (int i = 0; i < StoreTabs.Length; i++)
            {
                var (instrument, label, color) = StoreTabs[i];
                bool isOpen = instrument == open;
                var tab = new Rect(x + 24f + i * (tabW + 8f), y, tabW, tabH);
                bool hover = tab.Contains(Event.current.mousePosition);
                // It runs down behind the page, so only its top corners show round.
                Pill(new Rect(tab.x, tab.y + (isOpen ? 0f : 6f), tab.width, tab.height + 24f), StoreTabColour(color, isOpen, hover));
                GUI.Label(new Rect(tab.x, tab.y + (isOpen ? 0f : 6f), tab.width, tab.height - (isOpen ? 0f : 6f)), isOpen ? $"<b>{label}</b>" : label, _textCentre);
                if (!isOpen && GUI.enabled && GUI.Button(tab, GUIContent.none, GUIStyle.none)) _storeTab = instrument;
            }
            Pill(body, StoreTabColour(StoreTabs.First(t => t.instrument == open).color, true, false));

            float cw = (w - pad * 2f - gap) / 2f;
            for (int i = 0; i < gear.Count; i++)
            {
                var (name, price, blurb, forSale, _) = gear[i];
                var card = new Rect(body.x + pad + (i % 2) * (cw + gap), body.y + pad + (i / 2) * (cardH + gap), cw, cardH);
                Pill(card, Palette.Cream);
                GUI.Label(new Rect(card.x + 20, card.y + 4, card.width - 196, 34), $"<b>{name}</b>", _text);
                GUI.Label(new Rect(card.x + 20, card.y + 36, card.width - 196, 46), blurb, _small);
                var buyRect = new Rect(card.xMax - 164, card.y + (cardH - 56) / 2f, 150, 56);
                if (!forSale)
                    Button(buyRect, $"£{price}\n<size=16>coming soon</size>", Disabled, false);
                else if (Career.Owns(name) && Instruments.FromItem(name) is Instrument own)
                {
                    bool playing = own == Career.Instrument;
                    if (Button(buyRect, playing ? "Playing\n<size=16>owned</size>" : "Play it\n<size=16>owned</size>", playing ? Disabled : Palette.Butter, !playing))
                        _session.SwitchInstrument(own);
                }
                else if (Career.Owns(name))
                    Button(buyRect, "Owned", Disabled, false);
                else
                {
                    int cost = MusicStore.PriceNow(price);
                    bool canBuy = Career.Cash >= cost && Career.Inventory.Count < Career.InventorySlots;
                    string label = MusicStore.FreeForTesting ? $"Free\n<size=16>(testing; £{price})</size>" : canBuy ? $"Buy £{price}" : $"£{price}\n<size=16>not enough cash</size>";
                    if (Button(buyRect, label, canBuy ? Palette.Leaf : Disabled, canBuy))
                        Career.TryBuyItem(name, cost);
                }
            }
            return body.yMax;
        }

        static Color StoreTabColour(Color color, bool open, bool hover) =>
            open ? Color.Lerp(color, Palette.Cream, 0.45f) : hover ? Color.Lerp(color, Palette.Cream, 0.6f) : Color.Lerp(Card, color, 0.15f);
    }
}

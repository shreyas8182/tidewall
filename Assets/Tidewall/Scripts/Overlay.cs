using Tidewall.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tidewall.Game
{
    /// <summary>Overwatch's subtitles, the order being worked on, and the turret's heat gauge. Laid over the round display.</summary>
    public sealed class Overlay
    {
        private readonly VisualElement subtitle, box, order, orderFill, heat, heatFill, mark;
        private readonly VisualElement[] waves = new VisualElement[5];
        private readonly Label markText, line, orderTitle, orderCount, heatText;
        private string text = "";
        private float age, fade, orderShown, orderNews;
        private int letters = -1;
        private bool on;

        public Overlay(VisualElement parent)
        {
            subtitle = Add(parent, "radio");
            box = Add(subtitle, "radio-box");
            var wave = Add(box, "radio-wave");
            for (var i = 0; i < waves.Length; i++) waves[i] = Add(wave, "radio-bar");
            var words = Add(box, "radio-words");
            Text(words, "OVERWATCH", "radio-name");
            line = Text(words, "", "radio-line");
            mark = Add(parent, "mark");
            markText = Text(mark, "", "mark-text");
            Add(mark, "mark-arrow");
            order = Add(parent, "order");
            var head = Add(order, "order-head");
            orderTitle = Text(head, "", "order-title");
            orderCount = Text(head, "", "order-count");
            orderFill = Add(Add(order, "order-bar"), "order-fill");
            heat = Add(parent, "heat");
            heatFill = Add(Add(heat, "heat-bar"), "heat-fill");
            heatText = Text(heat, "", "heat-text");
            Reset();
        }

        private static VisualElement Add(VisualElement parent, string look)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList(look);
            parent.Add(e);
            return e;
        }

        private static Label Text(VisualElement parent, string text, string look)
        {
            var e = new Label(text) { pickingMode = PickingMode.Ignore };
            e.AddToClassList(look);
            parent.Add(e);
            return e;
        }

        public void Reset()
        {
            on = false;
            fade = orderShown = orderNews = 0;
            subtitle.style.opacity = order.style.opacity = 0;
            heat.style.display = mark.style.display = DisplayStyle.None;
        }

        /// <summary>Points at what to shoot next. Null takes the pointer away.</summary>
        public void Mark(string words, Vector2 at, bool hot, float time)
        {
            mark.style.display = words == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (words == null) return;
            markText.text = words;
            mark.EnableInClassList("hot", hot);
            mark.style.translate = new Translate(at.x, at.y - 5 * Mathf.Abs(Mathf.Sin(time * 4)));
        }

        /// <summary>Puts a line on screen. Null takes it off.</summary>
        public void Say(string words)
        {
            on = words != null;
            if (!on) return;
            text = words;
            age = 0;
            letters = -1;
        }

        /// <summary>Shows how an order ended, for a moment.</summary>
        public void OrderOver(string news, bool good)
        {
            orderTitle.text = news;
            orderCount.text = "";
            order.EnableInClassList("done", good);
            order.EnableInClassList("missed", !good);
            orderNews = 1.8f;
        }

        /// <summary>Aim is the crosshair's place on the panel: the heat bar sits right under it.</summary>
        public void Tick(Round round, Vector2 aim, float dt)
        {
            age += dt;
            fade = Mathf.MoveTowards(fade, on ? 1 : 0, dt * (on ? 7 : 3.5f));
            subtitle.style.opacity = fade;
            var fresh = Mathf.Exp(-age * 5); // a new line jumps in
            box.style.scale = Vector2.one * (1 + 0.10f * fresh);
            for (var i = 0; i < waves.Length; i++)
                waves[i].style.height = age * 42 < text.Length ? 8 + 22 * Mathf.Abs(Mathf.Sin(age * (9 + i * 2.3f) + i * 1.7f)) : 6;
            // The words arrive at speaking pace. The rest are there but clear, so the line never shifts.
            var shown = Mathf.Min(text.Length, (int)(age * 42));
            if (shown != letters)
            {
                letters = shown;
                line.text = shown >= text.Length ? text : text.Substring(0, shown) + "<alpha=#00>" + text.Substring(shown);
            }

            var orders = round.Orders;
            orderNews -= dt;
            var live = orders.Kind != OrderKind.None;
            if (live)
            {
                orderNews = 0;
                order.RemoveFromClassList("done");
                order.RemoveFromClassList("missed");
                orderTitle.text = (orders.Kind == OrderKind.Splats ? "Take out rivals" : orders.Kind == OrderKind.Scopes ? "Drop purple scopes" : "Land a headshot") + $"  +{orders.Bonus}";
                orderCount.text = $"{orders.Done}/{orders.Goal}";
                orderFill.style.width = Length.Percent((float)orders.Left * 100);
            }
            else orderFill.style.width = 0;
            orderShown = Mathf.MoveTowards(orderShown, live || orderNews > 0 ? 1 : 0, dt * 6);
            order.style.opacity = orderShown;
            order.style.translate = new Translate(24 * (1 - orderShown), 0);

            var player = round.Player;
            var width = Mathf.Max(400, heat.parent.resolvedStyle.width);
            heat.style.display = player.Mounted ? DisplayStyle.Flex : DisplayStyle.None;
            if (!player.Mounted) return;
            heatText.text = player.Overheated ? "TOO HOT! DUCK TO COOL" : player.Heat > 0.7 ? "GETTING HOT" : "HEAT";
            heat.style.translate = new Translate(Mathf.Clamp(aim.x, 120, width - 120), Mathf.Min(aim.y + 40, 540));
            heat.EnableInClassList("locked", player.Overheated);
            heat.EnableInClassList("warm", player.Heat > 0.7 && !player.Overheated);
            heat.style.opacity = player.Overheated ? 0.75f + 0.25f * Mathf.Sin(age * 18) : 1;
            heatFill.style.width = Length.Percent((float)player.Heat * 100);
            heatFill.style.backgroundColor = player.Overheated ? World.Hex(0xff3b24) : player.Heat < 0.5 ? Color.Lerp(World.Hex(0x4fe0e6), World.Hex(0xffc93d), (float)player.Heat * 2) : Color.Lerp(World.Hex(0xffc93d), World.Hex(0xff3b24), (float)player.Heat * 2 - 1);
        }
    }
}

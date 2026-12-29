using Tidewall.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tidewall.Game
{
    /// <summary>Overwatch's subtitles, the order being worked on, and the turret's heat gauge. Laid over the round display.</summary>
    public sealed class Overlay
    {
        private readonly VisualElement subtitle, order, orderFill, heat, heatFill;
        private readonly Label line, orderTitle, orderCount, heatText;
        private string text = "";
        private float age, fade, orderShown, orderNews;
        private int letters = -1;
        private bool on;

        public Overlay(VisualElement parent)
        {
            subtitle = Add(parent, "radio");
            Text(subtitle, "OVERWATCH", "radio-name");
            line = Text(subtitle, "", "radio-line");
            order = Add(parent, "order");
            var head = Add(order, "order-head");
            orderTitle = Text(head, "", "order-title");
            orderCount = Text(head, "", "order-count");
            orderFill = Add(Add(order, "order-bar"), "order-fill");
            heat = Add(parent, "heat");
            heatText = Text(heat, "", "heat-text");
            heatFill = Add(Add(heat, "heat-bar"), "heat-fill");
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
            heat.style.display = DisplayStyle.None;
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

        public void Tick(Round round, float dt)
        {
            age += dt;
            fade = Mathf.MoveTowards(fade, on ? 1 : 0, dt * (on ? 7 : 3.5f));
            subtitle.style.opacity = fade;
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
            heat.style.display = player.Mounted ? DisplayStyle.Flex : DisplayStyle.None;
            if (!player.Mounted) return;
            heatText.text = player.Overheated ? "Too hot. Let it cool" : player.IsDucked ? "Turret" : "Hold to fire";
            heatFill.style.width = Length.Percent((float)player.Heat * 100);
            heatFill.style.backgroundColor = player.Overheated ? World.Hex(0xff5a42) : Color.Lerp(World.Player, World.Hex(0xffb038), Mathf.Clamp01((float)player.Heat * 1.6f - 0.4f));
        }
    }
}

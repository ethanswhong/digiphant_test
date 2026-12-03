using UnityEngine;

namespace DigiPhant
{
    [RequireComponent(typeof(SojuphantGame))]
    public sealed class SojuphantGameHud : MonoBehaviour
    {
        static readonly Color Ink = new Color(.06f, .13f, .16f), Cream = new Color(1, .94f, .80f);
        static readonly Color Mint = new Color(.48f, .91f, .73f), Gold = new Color(1, .69f, .26f);
        static readonly Color Violet = new Color(.20f, .094f, .30f, .96f);
        static readonly Color Candy = new Color(.99f, .55f, .78f);
        static readonly Color Vanilla = new Color(1, .85f, .54f);

        SojuphantGame game;
        GUIStyle title, body, button, badge;
        bool Festival => game.controller.festivalTheme;

        void Awake() => game = GetComponent<SojuphantGame>();

        void OnGUI()
        {
            if (!game || !game.enabled || !game.controller || !game.controller.GameplayHudReady) return;
            if (title == null)
            {
                title = Style(25, SojuphantTypography.Display, FontStyle.Normal);
                body = Style(16, SojuphantTypography.Body, FontStyle.Normal);
                button = new GUIStyle(GUI.skin.button) { font = SojuphantTypography.Display, fontSize = 16, fixedHeight = 35, fontStyle = FontStyle.Normal };
                badge = new GUIStyle(title) { fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            }
            float left = game.controller.GameplayViewportLeft;
            float viewportWidth = Screen.width - left;
            if (viewportWidth < 130) return;
            float width = Mathf.Min(Festival ? 330 : 305, viewportWidth - 24);
            if (game.Finished) { DrawResults(left, viewportWidth); return; }
            var card = new Rect(Screen.width - width - 12, 12, width, game.Nearby ? 147 : 118);
            Panel(card, Festival ? Candy : Mint);
            if (Festival && width >= 245)
            {
                Label(card, 9, "SOJUPHANT", title, Vanilla);
                var counter = new Rect(card.xMax - 96, card.y + 12, 84, 31);
                Round(counter, new Color(.37f, .18f, .47f), 11);
                badge.normal.textColor = Candy;
                GUI.Label(counter, $"{game.Drinks}/{game.TotalStations} served", badge);
            }
            else Label(card, 9, $"SOJUPHANT  ·  {game.Drinks}/{game.TotalStations} served", title, Cream);
            Label(card, 39, $"Tipsiness  {Mathf.RoundToInt(game.Tipsiness * 100)}%   •   {TimeLabel(game.Elapsed)}", body, Cream);
            var bar = new Rect(card.x + 12, card.y + 66, card.width - 24, 7);
            if (Festival)
            {
                Round(bar, new Color(.41f, .25f, .48f), 4);
                if (game.Tipsiness > 0) Round(new Rect(bar.x, bar.y, bar.width * game.Tipsiness, bar.height), Vanilla, 4);
            }
            else
            {
                Fill(bar, new Color(.21f, .32f, .34f));
                Fill(new Rect(bar.x, bar.y, bar.width * game.Tipsiness, bar.height), Gold);
            }
            if (game.Nearby)
            {
                var station = game.Nearby;
                Label(card, 78, station.beverage, body, station.accent);
                string status = game.SipInProgress ? "Taking a sip…" : game.StumbleInProgress ? "Getting back up…"
                    : station.Consumed ? "Already served" : game.AutomaticSip ? "Drinker · Make the sip gesture" : !game.IsSettled ? "Slow down"
                    : game.TrunkReady ? "Trunk ready   •   Waiting for Drinker" : "Station nearby   •   Lower the trunk";
                Label(card, 104, status, body, game.TrunkReady ? Mint : Cream);
            }
            else Label(card, 81, game.AutomaticSip ? "Go to a drinking well" : "Navigate  •  Lower trunk  •  Drink", body, Cream);

            if (game.FeedbackRemaining > 0)
            {
                bool success = game.Feedback == SojuphantGame.CheersMessage;
                float size = Mathf.Min(viewportWidth - 24, 400);
                float x = left + (viewportWidth - size) / 2;
                var message = new Rect(x, Screen.height * .71f, size, 57);
                if (success)
                {
                    float age = 1.2f - game.FeedbackRemaining;
                    float spread = 30 + age * 125;
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * Mathf.PI / 4;
                        Vector2 point = message.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * .6f) * spread;
                        Fill(new Rect(point.x, point.y, 5, 9), i % 2 == 0 ? Gold : Festival ? Candy : Mint);
                    }
                }
                else
                {
                    Panel(message, Candy);
                    Label(message, 8, game.Feedback, body, Cream);
                }
            }

            if (game.showGameplayDebug) DrawDebug(card);
        }

        void DrawDebug(Rect card)
        {
            float height = 230;
            var debug = new Rect(card.x, card.yMax + 8, card.width, height);
            Fill(debug, Ink);
            GUILayout.BeginArea(new Rect(debug.x + 9, debug.y + 6, debug.width - 18, height - 12));
            GUILayout.Label("GAMEPLAY DEBUG", body);
            GUILayout.Label($"Tipsiness override: {game.DebugTipsiness:P0}", body);
            game.DebugTipsiness = GUILayout.HorizontalSlider(game.DebugTipsiness, -1, 1);
            if (GUILayout.Button("Use drink-based tipsiness", button)) game.DebugTipsiness = -1;
            if (GUILayout.Button("Practice next station", button)) game.PracticeNextStation();
            if (GUILayout.Button("Test drink attempt", button)) game.DebugAttempt();
            if (GUILayout.Button("Test finish sequence", button)) game.DebugFinish();
            GUILayout.EndArea();
        }

        void DrawResults(float left, float viewportWidth)
        {
            float width = Mathf.Min(420, viewportWidth - 24);
            var card = new Rect(left + (viewportWidth - width) / 2, 20, width, 173);
            Panel(card, Festival ? Candy : Gold);
            Label(card, 13, game.Drinks > 0 ? "What a finish!" : "Steady on your feet!", title, Gold);
            Label(card, 51, $"{game.Drinks}/{game.TotalStations} drinks served   •   {TimeLabel(game.Elapsed)}", body, Cream);
            Label(card, 81, game.ExportedPath == null ? "Run complete" : "Session data saved", body, Mint);
            if (GUI.Button(new Rect(card.x + 12, card.y + 120, width - 24, 36), "Play again", button)) game.Restart();
        }

        GUIStyle Style(int size, Font font, FontStyle fontStyle) => new GUIStyle(GUI.skin.label)
        {
            font = font, fontSize = size, fontStyle = fontStyle, wordWrap = true
        };

        static void Label(Rect card, float y, string text, GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(new Rect(card.x + 12, card.y + y, card.width - 24, 39), text, style);
        }

        static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void Panel(Rect rect, Color trim)
        {
            if (Festival)
            {
                Round(new Rect(rect.x, rect.y + 4, rect.width, rect.height), new Color(.09f, .035f, .15f, .7f), 16);
                Round(rect, trim, 16);
                Round(new Rect(rect.x + 2, rect.y + 3, rect.width - 4, rect.height - 5), Violet, 14);
                return;
            }
            Fill(rect, Ink);
            Fill(new Rect(rect.x, rect.y, rect.width, 4), trim);
        }

        static void Round(Rect rect, Color color, float radius) =>
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);

        static string TimeLabel(float seconds)
        {
            int elapsed = Mathf.FloorToInt(seconds);
            return $"{elapsed / 60:00}:{elapsed % 60:00}";
        }

    }
}

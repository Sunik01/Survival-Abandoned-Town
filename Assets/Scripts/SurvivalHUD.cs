using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Compact survival status bars for the third-person HUD.</summary>
public sealed class SurvivalHUD : MonoBehaviour
{
    private SurvivalPlayerController player;
    private GUIStyle titleStyle;
    private GUIStyle valueStyle;
    private GUIStyle deathStyle;
    private GUIStyle restartStyle;

    private void Awake() => player = GetComponent<SurvivalPlayerController>();

    private void OnGUI()
    {
        if (player == null) return;
        EnsureStyles();
        float scale = Mathf.Clamp(Screen.width / 1440f, 0.8f, 1.2f);
        float x = 22f * scale;
        float y = 22f * scale;
        float width = 278f * scale;
        float height = 104f * scale;
        DrawPanel(new Rect(x, y, width, height), new Color(0.035f, 0.05f, 0.055f, 0.82f));
        GUI.Label(new Rect(x + 14 * scale, y + 7 * scale, width - 28 * scale, 24 * scale), "SURVIVOR STATUS", titleStyle);
        DrawBar(x + 14 * scale, y + 37 * scale, width - 28 * scale, 17 * scale,
                "HEALTH", player.CurrentHealth / player.MaxHealth, new Color(0.72f, 0.16f, 0.13f),
                player.CurrentHealth, player.MaxHealth, scale);
        DrawBar(x + 14 * scale, y + 68 * scale, width - 28 * scale, 17 * scale,
                "STAMINA", player.CurrentStamina / player.MaxStamina, new Color(0.78f, 0.65f, 0.24f),
                player.CurrentStamina, player.MaxStamina, scale);
        if (player.IsDead)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.68f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, Screen.height * 0.4f, Screen.width, 70 * scale), "YOU HAVE FALLEN", deathStyle);
            GUI.Label(new Rect(0, Screen.height * 0.4f + 55 * scale, Screen.width, 35 * scale), "Restart the scene to try again", valueStyle);
            float buttonWidth = 220f * scale;
            float buttonHeight = 42f * scale;
            Rect restartRect = new Rect((Screen.width - buttonWidth) * 0.5f,
                Screen.height * 0.4f + 100f * scale, buttonWidth, buttonHeight);
            if (GUI.Button(restartRect, "RESTART", restartStyle))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }
    }

    private void DrawBar(float x, float y, float width, float height, string label, float ratio,
                         Color fill, float current, float max, float scale)
    {
        GUI.Label(new Rect(x, y - 2 * scale, 75 * scale, height + 4 * scale), label, valueStyle);
        float bx = x + 77 * scale;
        float bw = width - 77 * scale;
        DrawPanel(new Rect(bx, y, bw, height), new Color(0.13f, 0.15f, 0.15f, 1f));
        DrawPanel(new Rect(bx + 2 * scale, y + 2 * scale, Mathf.Max(0f, (bw - 4 * scale) * Mathf.Clamp01(ratio)), height - 4 * scale), fill);
        GUI.Label(new Rect(bx, y - 1 * scale, bw, height + 2 * scale),
                  Mathf.CeilToInt(current) + " / " + Mathf.CeilToInt(max), valueStyle);
    }

    private static void DrawPanel(Rect rect, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private void EnsureStyles()
    {
        if (titleStyle != null) return;
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        titleStyle.normal.textColor = new Color(0.9f, 0.9f, 0.83f);
        valueStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        valueStyle.normal.textColor = Color.white;
        deathStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        deathStyle.normal.textColor = new Color(0.88f, 0.2f, 0.14f);
        restartStyle = new GUIStyle(GUI.skin.button) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        restartStyle.normal.textColor = Color.white;
    }
}

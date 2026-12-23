namespace Dif.Common.Auth.Api;

using System.Text.Json;

/// <summary>
/// The theme scripts of the pages the authorization server renders, for the sign-in page and for the pages a host renders next to it. The
/// choice is stored in the browser, under the key of the host.
/// </summary>
public static class AuthPageScripts
{
    // Runs before the stylesheet to avoid a flash.
    private const string _initialize = """
        (function () {
          var root = document.documentElement, theme = null;
          try { theme = localStorage.getItem("__KEY__"); } catch (e) {}
          if (theme !== "light" && theme !== "dark") {
            theme = "light";
            try { if (window.matchMedia("(prefers-color-scheme: dark)").matches) theme = "dark"; } catch (e) {}
          }
          root.setAttribute("data-theme", theme);
        })();
        """;

    // Flips data-theme, stores the choice on this origin, keeps aria-pressed in sync.
    private const string _toggle = """
        (function () {
          var button = document.querySelector("[data-theme-toggle]");
          if (!button) return;
          function isDark() { return document.documentElement.getAttribute("data-theme") === "dark"; }
          function sync() { button.setAttribute("aria-pressed", isDark() ? "true" : "false"); }
          sync();
          button.addEventListener("click", function () {
            var next = isDark() ? "light" : "dark";
            document.documentElement.setAttribute("data-theme", next);
            try { localStorage.setItem("__KEY__", next); } catch (e) {}
            sync();
          });
        })();
        """;

    /// <summary>Applies the stored theme, or the one of the system. Place it in the head, before the styles.</summary>
    public static string Initialize(string storageKey) => WithKey(_initialize, storageKey);

    /// <summary>Connects the button that carries <c>data-theme-toggle</c>. Place it at the end of the body.</summary>
    public static string Toggle(string storageKey) => WithKey(_toggle, storageKey);

    private static string WithKey(string script, string storageKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        return script.Replace("\"__KEY__\"", JsonSerializer.Serialize(storageKey), StringComparison.Ordinal);
    }
}

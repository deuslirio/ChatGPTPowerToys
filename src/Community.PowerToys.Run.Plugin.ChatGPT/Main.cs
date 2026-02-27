// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web;
using Wox.Plugin.Settings;
using ManagedCommon;
using Wox.Infrastructure;
using Wox.Plugin;
using Wox.Plugin.Logger;
using BrowserInfo = Wox.Plugin.Common.DefaultBrowserInfo;

namespace Community.PowerToys.Run.Plugin.ChatGPT
{
    public class Main : IPlugin, IPluginI18n, IContextMenu, ISettingProvider, IReloadable, IDisposable
    {
        private const string OpenDesktopAppWhenAvailableOptionKey = "OpenDesktopAppWhenAvailable";

        // Should only be set in Init()
        private Action onPluginError;

        private PluginInitContext _context;

        private string _iconPath;

        private bool _disposed;

        private bool _openDesktopAppWhenAvailable;

        public static string PluginID => "2FA48E560F1D45C09FB969D6C403AA13";

        public string Name => Properties.Resources.plugin_name;

        public string Description => Properties.Resources.plugin_description;

        private static readonly CompositeFormat InBrowserName = System.Text.CompositeFormat.Parse(Properties.Resources.plugin_in_browser_name);
        private static readonly CompositeFormat Open = System.Text.CompositeFormat.Parse(Properties.Resources.plugin_open);
        private static readonly CompositeFormat SearhFailed = System.Text.CompositeFormat.Parse(Properties.Resources.plugin_search_failed);

        public IEnumerable<PluginAdditionalOption> AdditionalOptions
        {
            get
            {
                return new[]
                {
                    new PluginAdditionalOption
                    {
                        Key = OpenDesktopAppWhenAvailableOptionKey,
                        DisplayLabel = "Use ChatGPT desktop app when available",
                        DisplayDescription = "Prefer the installed ChatGPT desktop app; fall back to the browser if it is not found.",
                        PluginOptionType = PluginAdditionalOption.AdditionalOptionType.Checkbox,
                        Value = _openDesktopAppWhenAvailable,
                    },
                };
            }
        }

        public List<ContextMenuResult> LoadContextMenus(Result selectedResult)
        {
            return new List<ContextMenuResult>(0);
        }

        public List<Result> Query(Query query)
        {
            ArgumentNullException.ThrowIfNull(query);

            var results = new List<Result>();

            // empty query
            if (string.IsNullOrEmpty(query.Search))
            {
                string arguments = "https://chatgpt.com/";
                results.Add(new Result
                {
                    Title = Properties.Resources.plugin_description,
                    SubTitle = BuildSubTitleForEmptyQuery(),
                    QueryTextDisplay = string.Empty,
                    IcoPath = _iconPath,
                    ProgramArguments = arguments,
                    Action = action =>
                    {
                        if (!OpenDesktopApp(arguments) && !Helper.OpenCommandInShell(BrowserInfo.Path, BrowserInfo.ArgumentsPattern, arguments))
                        {
                            onPluginError();
                            return false;
                        }

                        return true;
                    },
                });
                return results;
            }
            else
            {
                string searchTerm = query.Search;

                var result = new Result
                {
                    Title = searchTerm,
                    SubTitle = BuildSubTitleForSearch(),
                    QueryTextDisplay = searchTerm,
                    IcoPath = _iconPath,
                };

                string arguments = $"https://chatgpt.com/?q={HttpUtility.UrlEncode(searchTerm)}";

                result.ProgramArguments = arguments;
                result.Action = action =>
                {
                    if (!OpenDesktopApp(arguments) && !Helper.OpenCommandInShell(BrowserInfo.Path, BrowserInfo.ArgumentsPattern, arguments))
                    {
                        onPluginError();
                        return false;
                    }

                    return true;
                };

                results.Add(result);
            }

            return results;
        }

        public void Init(PluginInitContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _context.API.ThemeChanged += OnThemeChanged;
            UpdateIconPath(_context.API.GetCurrentTheme());
            BrowserInfo.UpdateIfTimePassed();

            onPluginError = () =>
            {
                string errorMsgString = string.Format(CultureInfo.CurrentCulture, SearhFailed, BrowserInfo.Name ?? BrowserInfo.MSEdgeName);

                Log.Error(errorMsgString, this.GetType());
                _context.API.ShowMsg(
                    $"Plugin: {Properties.Resources.plugin_name}",
                    errorMsgString);
            };
        }

        public void UpdateSettings(PowerLauncherPluginSettings settings)
        {
            _openDesktopAppWhenAvailable = settings?.AdditionalOptions?.FirstOrDefault(x => x.Key == OpenDesktopAppWhenAvailableOptionKey)?.Value ?? false;
        }

        public string GetTranslatedPluginTitle()
        {
            return Properties.Resources.plugin_name;
        }

        public string GetTranslatedPluginDescription()
        {
            return Properties.Resources.plugin_description;
        }

        private void OnThemeChanged(Theme oldtheme, Theme newTheme)
        {
            UpdateIconPath(newTheme);
        }

        private void UpdateIconPath(Theme theme)
        {
            if (theme == Theme.Light || theme == Theme.HighContrastWhite)
            {
                _iconPath = "Images/ChatGPT.light.png";
            }
            else
            {
                _iconPath = "Images/ChatGPT.dark.png";
            }
        }

        private static string[] DesktopAppPaths()
        {
            return new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "ChatGPT", "ChatGPT.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ChatGPT", "ChatGPT.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "ChatGPT", "ChatGPT.exe"),
            };
        }

        private bool OpenDesktopApp(string arguments)
        {
            if (!_openDesktopAppWhenAvailable)
            {
                return false;
            }

            var appPath = DesktopAppPaths().FirstOrDefault(File.Exists);
            if (string.IsNullOrEmpty(appPath))
            {
                return false;
            }

            return Helper.OpenCommandInShell(appPath, "\"{0}\"", arguments);
        }

        private bool IsDesktopAppAvailable()
        {
            return _openDesktopAppWhenAvailable && DesktopAppPaths().Any(File.Exists);
        }

        private string BuildSubTitleForEmptyQuery()
        {
            if (IsDesktopAppAvailable())
            {
                return "In ChatGPT desktop app";
            }

            return string.Format(CultureInfo.CurrentCulture, InBrowserName, BrowserInfo.Name ?? BrowserInfo.MSEdgeName);
        }

        private string BuildSubTitleForSearch()
        {
            if (IsDesktopAppAvailable())
            {
                return "Prompt ChatGPT with desktop app";
            }

            return string.Format(CultureInfo.CurrentCulture, Open, BrowserInfo.Name ?? BrowserInfo.MSEdgeName);
        }

        public void ReloadData()
        {
            if (_context is null)
            {
                return;
            }

            UpdateIconPath(_context.API.GetCurrentTheme());
            BrowserInfo.UpdateIfTimePassed();
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                if (_context != null && _context.API != null)
                {
                    _context.API.ThemeChanged -= OnThemeChanged;
                }

                _disposed = true;
            }
        }
    }
}

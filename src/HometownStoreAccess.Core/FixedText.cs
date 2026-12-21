using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace HometownStoreAccess.Core
{
    /// <summary>
    /// Captions the game leaves in English in every language (written into its screens or code, not
    /// in its translation tables). <see cref="TextCleaner.Clean"/> passes every text the mod reads
    /// through <see cref="Translate"/>, so these are spoken in the mod's language. Only whole texts
    /// that match exactly (or one of the patterns) change.
    /// </summary>
    public static class FixedText
    {
        private static readonly Dictionary<string, string> Exact = new Dictionary<string, string>
        {
            // Reward ("Congratulations!!") screen.
            ["You Get"] = "reward_you_get",
            ["Popularity Up!"] = "reward_popularity_up",
            ["Trust"] = "reward_trust",
            ["Budget Up!"] = "reward_budget_up",
            ["Add Primary Need item!"] = "reward_primary_need",
            ["Add Secondary Need item!"] = "reward_secondary_need",
            ["Add Customer Skin!"] = "reward_new_look",
            // Other screens.
            ["Next Day"] = "fixed_next_day",
            ["Quit To OS"] = "fixed_quit_desktop",
            ["FullScreen"] = "fixed_fullscreen",
            ["Show Info"] = "fixed_show_info",
            ["LOAD GAME"] = "fixed_load_game",
            ["SAVE GAME"] = "fixed_save_game",
            ["No save yet"] = "fixed_no_save",
            ["File missing"] = "fixed_file_missing",
            ["Max"] = "fixed_max",
            ["None"] = "fixed_none",
            ["Are You Sure About That?"] = "fixed_are_you_sure",
            ["Master"] = "fixed_master_volume",
            ["BGM"] = "fixed_music_volume",
            ["SFX"] = "fixed_sound_volume",
            ["Save"] = "fixed_save",
            ["Return To Menu"] = "fixed_return_to_menu",
            ["Selling is disabled during the tutorial."] = "fixed_no_selling_tutorial",
            ["Enter text..."] = "fixed_save_name",
            // Credits headings (the names stay as written).
            ["Credit"] = "label_credits",
            ["Developed by"] = "fixed_developed_by",
            ["Core Team"] = "fixed_core_team",
            ["Collaborators"] = "fixed_collaborators",
            ["Testers"] = "fixed_testers",
            ["Speical Thanks"] = "fixed_special_thanks",
            ["Portrait Collection"] = "fixed_portraits",
            ["Character Collection"] = "fixed_characters",
            ["Give All"] = "fixed_give_all",
            ["Take All"] = "fixed_take_all",
            ["Size :"] = "fixed_size_label",
            ["Slot Limit"] = "fixed_slot_limit",
            ["Travel"] = "fixed_travel",
            ["Sell"] = "fixed_sell",
            ["All"] = "fixed_all",
            ["CheckOut"] = "fixed_checkout",
            ["Press 'Shift' to add 10"] = "fixed_shift_10",
            ["Customer Group"] = "fixed_customer_group",
            // The Customers panel's employee page (game 0.7.12).
            ["Employees"] = "fixed_employees",
            ["No employees yet"] = "fixed_no_employees",
            ["Holding"] = "fixed_holding",
            ["Working"] = "fixed_working",
            ["Customer"] = "fixed_customer",
            ["SideItem :"] = "fixed_side_item",
            ["StoreLevel Reqiure"] = "fixed_store_level_required",
            ["Event Journal"] = "fixed_event_journal",
            ["Select Skin"] = "fixed_select_skin",
            ["Confirm"] = "label_confirm",
            ["Cancel"] = "label_cancel",
            ["Daily Summary"] = "fixed_daily_summary",
            ["Total Customer:"] = "fixed_total_customers",
            ["Sastified Customer:"] = "fixed_satisfied_customers",
            ["Income"] = "fixed_income",
            ["Expense"] = "fixed_expense",
            ["Total Profit:"] = "fixed_total_profit",
            ["PAUSED"] = "fixed_paused",
            ["Master :"] = "fixed_master_volume",
            ["BGM :"] = "fixed_music_volume",
            ["SFX :"] = "fixed_sound_volume",
            ["LOAD & SAVE"] = "fixed_load_and_save",
            ["Save Name"] = "fixed_save_name",
            ["Date"] = "fixed_date",
            ["Money"] = "fixed_money",
            ["New Save Game"] = "fixed_new_save",
            ["*Warning : Save Game will Overwrite"] = "fixed_overwrite_warning",
            ["Progress will be saved up to the last completed phase."] = "fixed_progress_saved",
            ["Just want you to know"] = "fixed_just_so_you_know",
            ["Are you sure about that?"] = "fixed_are_you_sure",
            ["Your Game is Being Saved..."] = "fixed_saving",
            ["*Save is enabled after completing the tutorial."] = "fixed_save_after_tutorial",
            ["You don’t have any buildings available."] = "fixed_no_buildings",
            // A machine's daily-limit warning (ManufacturePanel, game 0.7.12).
            ["*Reach Limit Per Day"] = "fixed_reach_limit",
            // The button of the game's notice popup (NotiflyPanel), English in every language.
            ["Ok"] = "fixed_ok",
            // Credits.
            ["And to all supporters who believed in the journey."] = "fixed_credits_supporters",
        };

        private sealed class Pattern
        {
            public Regex Regex;
            public string Key;
        }

        // Amounts may have thousands separators ("1,000 baht"): the whole number is one amount.
        private static readonly Regex Baht = new Regex(@"^(-?\d{1,3}(?:,\d{3})+|-?\d+) baht$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex InnerBaht = new Regex(@"(?<![\w.,])(-?\d{1,3}(?:,\d{3})+|-?\d+) baht\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // A number too long for an amount (typed into a save name, say) stays as it is written.
        private static object Amount(string digits) =>
            long.TryParse(digits.Replace(",", string.Empty), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long n) ? (object)n : digits;

        // "+18฿", "-11฿", "236 ฿": the baht sign, which some voices skip or spell out.
        private static readonly Regex BahtSign = new Regex(@"([+-]?)(\d{1,3}(?:,\d{3})+|\d+) ?\u0E3F", RegexOptions.Compiled);

        // TradePanel: $"Not Enough Storage Space for {item}", where the item prints as "Candy (Item)".
        private static readonly Regex NoSpace = new Regex(@"^Not Enough Storage Space for (.+?)(?: \((?:Item|Building|Shelf)\))?$", RegexOptions.Compiled);
        private const string NoSpaceKey = "fixed_no_storage_space";

        // ContentEmployeeGroup.statsText (after TextCleaner collapses whitespace):
        // "{role} Walk 3 • Run 5 • Work 2 tick • Hands 4"
        private static readonly Regex EmployeeStats = new Regex(@"^(.+?)\s+Walk\s+(\S+)\s+\u2022\s+Run\s+(\S+)\s+\u2022\s+Work\s+(\d+)\s+tick\s+\u2022\s+Hands\s+(\d+)$", RegexOptions.Compiled);
        private const string EmployeeStatsKey = "emp_stats";

        private static readonly Dictionary<string, string> EmployeeRoles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Restocker"] = "emp_role_restocker",
        };

        /// <summary>Translates an employee role name (such as "Restocker") into the mod's language.</summary>
        public static string TranslateEmployeeRole(string role)
        {
            if (string.IsNullOrEmpty(role)) return string.Empty;
            string trimmed = role.Trim();
            return EmployeeRoles.TryGetValue(trimmed, out string key) ? Loc.Get(key) : trimmed;
        }

        // Credits: "Yotsaphat Lapharotkit [Director, Game Designer, Programmer]".
        private static readonly Regex CreditRoles = new Regex(@"^(.+?) \[([A-Za-z ,\-]+)\]$", RegexOptions.Compiled);
        private static readonly Dictionary<string, string> Roles = new Dictionary<string, string>
        {
            ["Director"] = "credit_director",
            ["Game Designer"] = "credit_game_designer",
            ["Programmer"] = "credit_programmer",
            ["Assist Game Designer"] = "credit_assist_game_designer",
            ["Art Director"] = "credit_art_director",
            ["Marketing"] = "credit_marketing",
            ["Tech-Art"] = "credit_tech_art",
        };

        /// <summary>A credits line with its roles in the mod's language ("Name: role, role"); null when it is not one.</summary>
        private static string Credit(string text)
        {
            Match m = CreditRoles.Match(text);
            if (!m.Success) return null;
            var roles = new List<string>();
            foreach (string part in m.Groups[2].Value.Split(','))
            {
                if (!Roles.TryGetValue(part.Trim(), out string key)) return null;
                roles.Add(Loc.Get(key));
            }
            return m.Groups[1].Value + ": " + string.Join(", ", roles.ToArray());
        }

        /// <summary>The name shown to the player for a game asset name ("Candy"); set by the plugin.</summary>
        public static Func<string, string> AssetName = name => name;

        private static readonly Pattern[] Patterns =
        {
            new Pattern { Regex = Baht, Key = "money_baht" },
            new Pattern { Regex = new Regex(@"^Level (\d+)$", RegexOptions.Compiled), Key = "reward_level" },
            new Pattern { Regex = new Regex(@"^Day (\d+)$", RegexOptions.Compiled), Key = "fixed_day" },
            new Pattern { Regex = new Regex(@"^Size ?: ?(\d+)$", RegexOptions.Compiled), Key = "fixed_size" },
            new Pattern { Regex = new Regex(@"^Hometown Store Version: ?(.+)$", RegexOptions.Compiled), Key = "fixed_game_version" },
            new Pattern { Regex = new Regex(@"^Version: ?(.+)$", RegexOptions.Compiled), Key = "fixed_version" },
        };

        // The day summary names an upkeep bill "<building name>Upkeep" (SummaryPanel.AddUpkeepBill).
        private const string UpkeepSuffix = "Upkeep";
        private const string UpkeepKey = "fixed_upkeep_bill";

        /// <summary>Every mod string key used here (for tests).</summary>
        public static IEnumerable<string> Keys
        {
            get
            {
                foreach (string k in Exact.Values) yield return k;
                foreach (Pattern p in Patterns) yield return p.Key;
                yield return UpkeepKey;
                yield return NoSpaceKey;
                yield return EmployeeStatsKey;
                foreach (string k in EmployeeRoles.Values) yield return k;
                foreach (string k in Roles.Values) yield return k;
            }
        }

        /// <summary>The text in the mod's language when it is one of the fixed English captions; otherwise unchanged.</summary>
        public static string Translate(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (Exact.TryGetValue(text, out string key)) return Loc.Get(key);
            if (text.IndexOf('\u0E3F') >= 0)
            {
                text = BahtSign.Replace(text, m => m.Groups[1].Value + Loc.Get("money_baht", Amount(m.Groups[2].Value)));
            }
            if (text[text.Length - 1] == ']')
            {
                string credit = Credit(text);
                if (credit != null) return credit;
            }
            if (text.IndexOf('\u2022') >= 0)
            {
                Match emp = EmployeeStats.Match(text);
                if (emp.Success)
                {
                    return TranslateEmployeeRole(emp.Groups[1].Value) + ", " + Loc.Get(EmployeeStatsKey, emp.Groups[2].Value, emp.Groups[3].Value, emp.Groups[4].Value, emp.Groups[5].Value);
                }
            }
            Match noSpace = text[0] == 'N' ? NoSpace.Match(text) : Match.Empty;
            if (noSpace.Success) return Loc.Get(NoSpaceKey, AssetName(noSpace.Groups[1].Value));
            if (text.Length > UpkeepSuffix.Length && text.EndsWith(UpkeepSuffix, StringComparison.Ordinal))
            {
                return Loc.Get(UpkeepKey, text.Substring(0, text.Length - UpkeepSuffix.Length).TrimEnd());
            }
            // Amounts the game writes in English inside other text ("Upgrade: 500 baht").
            if (text.IndexOf(" baht", StringComparison.OrdinalIgnoreCase) > 0 && !Baht.IsMatch(text))
            {
                text = InnerBaht.Replace(text, m => Loc.Get("money_baht", Amount(m.Groups[1].Value)));
            }
            char first = text[0];
            // Direct dispatch by first character instead of trying every pattern.
            int pIndex;
            if (char.IsDigit(first) || first == '-') pIndex = 0;
            else if (first == 'L') pIndex = 1;
            else if (first == 'D') pIndex = 2;
            else if (first == 'S') pIndex = 3;
            else if (first == 'H') pIndex = 4;
            else if (first == 'V') pIndex = 5;
            else return text;
            Pattern p = Patterns[pIndex];
            Match m2 = p.Regex.Match(text);
            if (!m2.Success) return text;
            if (pIndex == 0) return Loc.Get(p.Key, Amount(m2.Groups[1].Value));
            var args = new object[m2.Groups.Count - 1];
            for (int i = 1; i < m2.Groups.Count; i++) args[i - 1] = m2.Groups[i].Value;
            return Loc.Get(p.Key, args);
        }
    }
}

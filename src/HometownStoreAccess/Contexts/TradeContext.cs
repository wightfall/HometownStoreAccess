using System.Collections.Generic;
using System.Linq;
using HometownStoreAccess.Audio;
using HometownStoreAccess.Core;
using HometownStoreAccess.Game;
using HometownStoreAccess.Speech;
using HometownStoreAccess.UI;
using UnityEngine;
using UnityEngine.UI;

namespace HometownStoreAccess.Contexts
{
    /// <summary>
    /// A shop on the map. The products come from the shop's own data, not from the game's visible list,
    /// so every product can be reached: Ctrl+Up / Ctrl+Down (or the Category item) switch between all
    /// products, all goods, one goods category, all buildings and one building category. The game's
    /// own type tabs and filters follow, so a sighted helper sees the same list.
    /// Left/Right change the quantity in the basket (Shift: 10), Enter adds one, Ctrl+I gives details.
    /// </summary>
    internal sealed class TradeContext : ScreenContext
    {
        private const string Goods = "item";
        private const string Buildings = "shelf";

        private readonly CategoryFilter _filter;
        private LocationProfile _profile;

        public TradeContext()
        {
            _filter = new CategoryFilter(CategoryName, IsProduct) { OnChanged = SyncGameTabs };
        }

        public override string Id => "trade";
        public override int Priority => 65;

        private static TradePanel Panel => UIPanelManager.Instance != null ? UIPanelManager.Instance.tradePanel : null;

        public override bool IsActive() => Panel != null && Panel.gameObject.activeInHierarchy;

        // A new visit (another shop, or the same shop opened again) starts at the top of the list;
        // coming back from a popup over the shop keeps the focus where it was.
        private bool _freshVisit;

        public override bool ResetFocusOnEnter => _freshVisit;

        public override void OnEnter()
        {
            TradePanel p = Panel;
            _freshVisit = p != null && p.locationProfile != _profile;
            if (_freshVisit)
            {
                // A different shop: start again with every product.
                _profile = p.locationProfile;
                _filter.Cycle.Reset();
                ClearGameFilters(p);
            }
        }

        public override void OnExit()
        {
            // Closed (not just covered by a popup): the next visit starts with every product.
            if (!IsActive()) _profile = null;
        }

        public override string Title()
        {
            TradePanel p = Panel;
            // (The game writes the name only for another shop than last time: after a change of language it is the old one.)
            string name = p.locationProfile != null && p.locationProfile.locationTradeID != null ? GameText.Name(p.locationProfile.locationTradeID) : UiUtil.Text(p.locationNameText);
            return TextCleaner.Join(", ", name, Loc.Get("trade_cash", UiUtil.Text(p.currentCashText)));
        }

        public override bool HandleInput() => _filter.HandleKeys();

        private static bool IsProduct(NavItem i) => i.Key != null && (i.Key.StartsWith("gi:") || i.Key.StartsWith("gs:"));

        private static string CategoryOf(Item item) => Goods + ":" + item.itemCategory;

        private static string CategoryOf(Building b) => Buildings + ":" + b.buildingCategory;

        private static string CategoryName(string option)
        {
            if (option == CategoryCycle.All) return Loc.Get("cat_all_products");
            if (option == Goods) return Loc.Get("cat_goods");
            if (option == Buildings) return Loc.Get("cat_buildings");
            int colon = option.IndexOf(':');
            string name = CategoryLabel(colon >= 0 ? option.Substring(colon + 1) : option);
            // Buildings are filtered by the goods they hold: "Buildings: Drinks".
            return option.StartsWith(Buildings + ":") ? Loc.Get("cat_buildings_of", name) : name;
        }

        /// <summary>The game names categories with raw enum names ("FoodAndSnack"); translate them.</summary>
        public static string CategoryLabel(string raw)
        {
            string key = "cat_" + raw;
            return Loc.Has(Loc.Language, key) || Loc.Has(Loc.English, key) ? Loc.Get(key) : TextCleaner.HumanizeName(raw);
        }

        public override void Build(List<NavItem> items)
        {
            TradePanel p = Panel;
            if (p == null || p.locationProfile == null) return;
            LocationProfile lp = p.locationProfile;
            List<TradeItemSet> goods = (lp.currentItemList ?? new List<TradeItemSet>()).Where(s => s != null && s.item != null).ToList();
            List<TradeShelfSet> buildings = (lp.currentShelfList ?? new List<TradeShelfSet>()).Where(s => s != null && s.shelf != null).ToList();
            _filter.Prepare(goods.Select(s => CategoryOf(s.item)).Concat(buildings.Select(s => CategoryOf(s.shelf))));

            string top = Loc.Get("group_trade_filters");
            if (_filter.Active) items.Add(_filter.Item(top));
            UiScan.AddControl(items, p.searchInputField, top, () => Loc.Get("label_search"));

            // The game's search box matches the start of product names; keep that.
            string search = p.searchInputField != null ? p.searchInputField.text.Trim().ToLower() : string.Empty;
            bool Found(string name) => search.Length == 0 || (name ?? string.Empty).ToLower().StartsWith(search);

            int count = 0;
            string goodsGroup = Loc.Get("group_goods");
            foreach (TradeItemSet s in goods.Where(s => _filter.Matches(CategoryOf(s.item))).OrderBy(s => GameText.Name(s.item)))
            {
                if (!Found(GameText.Name(s.item))) continue;
                items.Add(Product(p, s.item, null, goodsGroup, "gi:"));
                count++;
            }
            string buildingGroup = Loc.Get("group_buildings");
            foreach (TradeShelfSet s in buildings.Where(s => _filter.Matches(CategoryOf(s.shelf))).OrderBy(s => GameText.Name(s.shelf)))
            {
                if (!Found(GameText.Name(s.shelf))) continue;
                items.Add(Product(p, null, s.shelf, buildingGroup, "gs:"));
                count++;
            }
            if (count == 0) items.Add(new TextItem(Loc.Get("trade_nothing"), "nogoods") { Group = goodsGroup });

            // The basket: change amounts here too, without looking for the product again.
            string basket = Loc.Get("group_basket");
            foreach (Item it in p.basketItem.Keys.ToList()) items.Add(Product(p, it, null, basket, "bi:"));
            foreach (Building b in p.basketShelf.Keys.ToList()) items.Add(Product(p, null, b, basket, "bs:"));
            items.Add(new TextItem(() => Loc.Get("trade_totals", UiUtil.Text(p.summaryPriceText), UiUtil.Text(p.balanceSumText)), "totals") { Group = basket });
            if (p.checkOutButton != null && p.checkOutButton.gameObject.activeInHierarchy)
            {
                Button checkoutBtn = p.checkOutButton;
                items.Add(new ActionItem(() => Loc.Get("label_checkout"), () =>
                {
                    if (!checkoutBtn.IsInteractable())
                    {
                        int price = p.SummaryBasketPrice();
                        bool shortCash = ResourceManager.Instance != null && price > 0 && !ResourceManager.Instance.CanRemoveCash(price);
                        AudioCues.Play(Cue.Error);
                        SpeechService.Say(Loc.Get(shortCash ? "trade_not_enough_money" : "state_unavailable"), true);
                        return;
                    }
                    int mark = AudioCues.GameSoundMark;
                    UiUtil.Click(checkoutBtn.gameObject);
                    AudioCues.PlayUnlessGame(Cue.Activate, mark);
                }, "checkout")
                {
                    Group = basket,
                    OwnSound = true,
                    TargetObject = checkoutBtn.gameObject,
                    ValueFunc = () =>
                    {
                        if (checkoutBtn.IsInteractable()) return null;
                        int price = p.SummaryBasketPrice();
                        bool shortCash = ResourceManager.Instance != null && price > 0 && !ResourceManager.Instance.CanRemoveCash(price);
                        return Loc.Get(shortCash ? "trade_not_enough_money" : "state_unavailable");
                    },
                });
            }
            Transform close = p.transform.Find("Close Button");
            if (close != null) UiScan.AddControl(items, close.GetComponent<Button>(), basket, () => Loc.Get("label_close"));
        }

        /// <summary>The game keeps the search text and the category of the last shop: this one would seem to lack goods.</summary>
        private static void ClearGameFilters(TradePanel p)
        {
            bool search = p.searchInputField != null && p.searchInputField.text.Length > 0;
            if (!search && p.selectedCategories.Count == 0) return;
            if (search) p.searchInputField.SetTextWithoutNotify(string.Empty);
            p.selectedCategories.Clear();
            p.Refresh();
        }

        /// <summary>Keeps the game's type tab and category filter in step with the mod's category.</summary>
        private static void SyncGameTabs(string option)
        {
            TradePanel p = Panel;
            if (p == null) return;
            try
            {
                if (option != CategoryCycle.All)
                {
                    p.currentType = option.StartsWith(Buildings) ? TradePanel.TradeType.Shelf : TradePanel.TradeType.Item;
                }
                p.selectedCategories.Clear();
                int colon = option.IndexOf(':');
                if (colon > 0 && System.Enum.IsDefined(typeof(ObjectCategory), option.Substring(colon + 1)))
                {
                    p.selectedCategories.Add((ObjectCategory)System.Enum.Parse(typeof(ObjectCategory), option.Substring(colon + 1)));
                }
                p.Refresh();
            }
            catch (System.Exception e)
            {
                Log.Debug("Trade tab sync failed: " + e.Message);
            }
        }

        private static NavItem Product(TradePanel p, Item item, Building shelf, string group, string keyPrefix)
        {
            string name = item != null ? GameText.Name(item) : GameText.Name(shelf);
            string key = keyPrefix + (item != null ? item.name : shelf.name);
            return new ActionItem(() => name, () => Change(p, item, shelf, 1), key)
            {
                Group = group,
                ValueFunc = () => ProductValue(p, item, shelf),
                DetailFunc = () => ProductDetail(p, item, shelf),
                OnActivateAlt = () => Change(p, item, shelf, 10),
                OnAdjust = (dir, large) =>
                {
                    Change(p, item, shelf, dir * (large ? 10 : 1));
                    return true;
                },
            };
        }

        private static (int stock, float price, int inBasket) Data(TradePanel p, Item item, Building shelf)
        {
            if (p == null || p.locationProfile == null) return (0, 0f, 0);
            if (item != null)
            {
                TradeItemSet s = p.locationProfile.currentItemList != null ? p.locationProfile.currentItemList.FirstOrDefault(x => x.item == item) : null;
                int n = 0;
                if (p.basketItem != null) p.basketItem.TryGetValue(item, out n);
                return (s != null ? s.amount : 0, s != null ? s.pricePerUnit : 0f, n);
            }
            TradeShelfSet ss = p.locationProfile.currentShelfList != null ? p.locationProfile.currentShelfList.FirstOrDefault(x => x.shelf == shelf) : null;
            int m = 0;
            if (p.basketShelf != null) p.basketShelf.TryGetValue(shelf, out m);
            return (ss != null ? ss.amount : 0, ss != null ? ss.pricePerUnit : 0f, m);
        }

        private static string ProductValue(TradePanel p, Item item, Building shelf)
        {
            var (stock, price, inBasket) = Data(p, item, shelf);
            // Goods customers asked for and did not find today (setting UnmetWishes).
            string wish = UnmetWishes.ForProduct(item);
            if (stock <= 0 && inBasket == 0) return TextCleaner.Join(", ", Loc.Get("trade_sold_out", PriceText.Each(price)), wish);
            return TextCleaner.Join(", ", Loc.Get("goods_value", PriceText.Each(price), inBasket, stock), wish);
        }

        private static string ProductDetail(TradePanel p, Item item, Building shelf)
        {
            var (_, price, _) = Data(p, item, shelf);
            if (item != null)
            {
                int profit = Mathf.RoundToInt(item.marketValue - price);
                return TextCleaner.Join(". ", GameText.ItemDetails(item, withValue: false), GameText.OwnShelves(item), Loc.Get("goods_profit", Mathf.RoundToInt(item.marketValue), profit), Hints.Get("hint_trade"));
            }
            return TextCleaner.Join(". ", GameText.BuildingInfo(shelf), Hints.Get("hint_trade"));
        }

        private static bool OnOffer(TradePanel p, Item item, Building shelf) => item != null
            ? p.locationProfile.currentItemList != null && p.locationProfile.currentItemList.Any(x => x.item == item)
            : p.locationProfile.currentShelfList != null && p.locationProfile.currentShelfList.Any(x => x.shelf == shelf);

        private static void Change(TradePanel p, Item item, Building shelf, int delta)
        {
            var before = Data(p, item, shelf);
            if (delta < 0) delta = -Mathf.Min(-delta, before.inBasket);
            if (delta == 0)
            {
                AudioCues.Play(Cue.Edge);
                SpeechService.Say(ProductValue(p, item, shelf), true);
                return;
            }
            if (delta < 0 && !OnOffer(p, item, shelf))
            {
                // Left in the basket on another day and not for sale today: the game keeps it there and refuses
                // the whole purchase, so it can be taken out here.
                if (item != null) p.basketItem.Remove(item);
                else p.basketShelf.Remove(shelf);
                p.Refresh();
            }
            else if (item != null) p.ModifyBasketItemQuantity(item, delta);
            else p.ModifyBasketShelfQuantity(shelf, delta);
            var after = Data(p, item, shelf);
            if (after.inBasket == before.inBasket) AudioCues.Play(Cue.Edge);
            SpeechService.Say(TextCleaner.Join(", ", Loc.Get("in_basket", after.inBasket, after.stock), Loc.Get("trade_totals", UiUtil.Text(p.summaryPriceText), UiUtil.Text(p.balanceSumText))), true);
            // The basket section gained or lost a line. When it was the focused line, the focus goes to the
            // next one in the basket, and that is said.
            AccessibilityRoot.Instance.Contexts.Refresh(true);
        }

        public override IEnumerable<string> HelpLines()
        {
            yield return Loc.Get("help_trade");
        }
    }
}

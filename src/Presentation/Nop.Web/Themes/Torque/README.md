# FoxNetSoft Torque - theme for nopCommerce 5.00

A free storefront theme by FoxNetSoft for **automotive parts** shops: car parts, tyres, wheels, tools,
garage equipment and accessories. Strong and technical: charcoal bars, a red signal colour, condensed
uppercase headings, monospace part numbers, chamfered buttons and a tyre-tread motif.

It works on its own; the optional companion plugin **FoxNetSoft.ThemeTorque** ("Torque Theme Settings") adds
the colour presets, layout options, the finder panels (part number, tyre size, wheel size), the USP strip,
promo tiles, the brand logo strip, the footer text and custom CSS.

## Install

1. Admin > Configuration > Local plugins > **Upload plugin or theme**, choose `foxnetsoft.themetorque.zip`.
   It contains the theme (`Themes\Torque`) and the plugin (`Plugins\FoxNetSoft.ThemeTorque`).
   Without the upload: copy the folder `Torque` to `<site>\Themes\` (and the plugin folder to `<site>\Plugins\`).
2. Admin > Configuration > Settings > General settings > **Store theme**: choose *FoxNetSoft Torque*
   (per store in a multi-store installation). Restart the application once after copying the files.
3. Optional: install *Torque Theme Settings* in Local plugins and set the theme up on its configure page
   (FoxNetSoft > Torque theme > Settings). No serial number is needed: the theme and the plugin are free.
4. Click through the home page, a category, a product, the cart and the checkout once.

The theme has `"SupportRTL": true`: one stylesheet serves left-to-right and right-to-left languages.

## Set up the store for parts

| What | Where in nopCommerce 5.00 | Torque shows it as |
|---|---|---|
| Expert phone in the header and footer | Configuration > Stores > *Company phone number* | phone block with the `tel:` link (empty: a "Contact us" link) |
| Part numbers on the product page | Catalog settings: *Show SKU on product details page*, *Show manufacturer part number*, *Show GTIN* | the part-numbers plate under the title, with copy buttons |
| Part numbers on product cards | Catalog settings: *Show SKU on catalog pages*; the MPN follows *Show manufacturer part number* | small `SKU` / `MPN` chips |
| Part-number search | nothing to switch on: the standard search matches the **exact SKU**, the **exact manufacturer part number** and attribute combination SKUs (besides words in the name). Keep *Search term minimum length* at or below your shortest part number. With a search provider plugin (for example nop's Lucene) keep `catalogsettings.usestandardsearchwhennoresults = true` (Settings > All settings; default true), otherwise part numbers are not found | header search ("Part number, SKU or keyword") and the "Search by part number" panel |
| Search by vehicle (Year / Make / Model) | Catalog > **Filter level values (YMM)** (the vehicles, mapped to products) and Configuration > Settings > **Filter (YMM) settings**: *Filter level enabled*, *Display on home page*, *Display on product details page*; rename the levels in the language resources `Enums.Nop.Core.Domain.FilterLevels.FilterLevelEnum.FilterLevel1..3` | "Search by vehicle" panel in the home finder row, the results page `/search-ymm/`, the "Compatible with" table on the product page, and the header **Garage** button |
| Fitment table from specification attributes | Catalog > Attributes > Specification attributes: create a **specification attribute group** named `Fitment` (or `Compatibility`, `Vehicle fitment`, `Fits`; the list is the resource `Themes.Torque.Fitment.GroupNames`). Put one specification attribute per vehicle in it (name = the vehicle, e.g. "Compact hatchback, 3rd generation"); on each product add the options that fit (years, engines, "Front axle only") as specification attributes, *Show on product page* on | "Fitment & compatibility" table (vehicle + chips) beside the technical data, and a "Check vehicle fitment" link under the title |
| Tyre / wheel size finders | Specification attributes such as Width, Aspect ratio, Rim with options, on products with *Allow filtering*; Catalog settings: *Enable specification attribute filtering*; then the companion plugin's finder settings (category + attribute ids) | "Search by tyre size" / "Search by wheel size" panels that open the category with nop's own filter `?specs=` |
| Category nav icons | Content management > Menus > main menu item > **CSS class**, e.g. `torque-icon-tyre` | red icon before the item; `torque-nav-hot` paints the item in the signal colour |
| Brand logos | Catalog > Manufacturers with a picture (display order) | "Shop by brand" strip (companion plugin) |
| Hero | Content management > Topics > **HomepageText**: title = big heading, body = text; `<a class="button-1">` / `<a class="button-2">` links become buttons; a picture in the body becomes the angled photo on the right | charcoal hero with the tread texture (a compact strip when a slider is above) |

Menu item icon classes: `torque-icon-tyre`, `-wheel`, `-brake`, `-engine`, `-oil`, `-battery`, `-spark`, `-bulb`,
`-airfilter`, `-suspension`, `-exhaust`, `-wiper`, `-seat`, `-steering`, `-toolbox`, `-tools`, `-jack`, `-wrench`,
`-gear`, `-car`, `-garage`, `-ruler`, `-fuel`, `-spray`, `-tag`, `-gift`, `-star`, `-box`.

## What the theme changes

Views overridden (each started as a copy of the nopCommerce 5.00 default view; every widget zone, id, class and
script hook of the default view is kept):

| View | Change |
|---|---|
| `Views/_ViewImports.cshtml` | copy of nop's |
| `Views/Shared/Head.cshtml` | one stylesheet (`styles.css`) for LTR and RTL |
| `Views/Shared/_Root.cshtml` | sticky header wrapper, navigation = mobile drawer, back-to-top button, `torque.js` |
| `Views/Shared/_Header.cshtml` | dark topbar; main bar with logo, part-number search, expert phone, links; zone `torque_header_topbar` |
| `Views/Shared/Components/HeaderLinks/Default.cshtml` | account / wishlist / inbox icon buttons, **Garage** button (zone `torque_header_garage`), cart as the red block |
| `Views/Shared/Components/SearchBox/Default.cshtml` | placeholder "Part number, SKU or keyword" (resource `Themes.Torque.Search.Placeholder`) |
| `Views/Shared/Components/FilterLevelValueSearch/Default.cshtml` | nop's Year / Make / Model search as the "Search by vehicle" finder panel |
| `Views/Shared/Components/Footer/Default.cshtml` | hazard stripe, newsletter band, charcoal columns with the expert hotline, payment marks, bottom bar |
| `Views/Shared/_ProductBox.cshtml` | card with sale / NEW tags, SKU / MPN chips, compare and wishlist over the picture |
| `Views/Home/Index.cshtml` | hero, finder row, USP, "Shop by category", featured, promo, brands, best sellers |
| `Views/Catalog/CategoryTemplate.ProductsInGridOrLines.cshtml` | title band, zone `torque_vehicle_finder`, subcategory chips |
| `Views/Product/ProductTemplate.Simple.cshtml` | manufacturer line, part-numbers plate, zone `torque_product_fitment`, charcoal buy panel, fitment + technical data, description |
| `Views/Product/_SKU_Man_GTIN_Ven.cshtml` | the part-numbers plate (copy buttons by `torque.js`) |
| `Views/Product/_ProductSpecifications.cshtml` | fitment groups as the fitment table, the other groups as "Technical data" |
| `Views/Product/_Availability.cshtml` | class `stock--out` on an out-of-stock product |

Everything else (cart, checkout, account, blog, search, compare, wishlist, topics, ...) is styled by CSS only.

## Widget zones added by Torque

| Zone | Where | Filled by |
|---|---|---|
| `torque_header_topbar` | topbar, next to "Contact us" | any widget |
| `torque_header_garage` | header, Garage button slot (a button with class `torque-garage--plugin` hides the native one) | future vehicle plugin |
| `torque_home_hero` | home page, after `home_page_top` | slider plugins (FoxNetSoft SliderManager) |
| `torque_vehicle_finder` | home finder row, and category pages under the title (additionalData = the category model) | future vehicle finder plugin; empty = nothing shown |
| `torque_home_finders` | home finder row | companion plugin (part number, size finders) |
| `torque_home_usp`, `torque_home_promo`, `torque_home_brands` | home page | companion plugin |
| `torque_product_fitment` | product page, under the part numbers | future "does it fit my vehicle?" plugin |
| `torque_footer_about` | footer, first column | companion plugin |

Finder row contract for plugins: render one element with class `torque-finder` per panel; inside, use
`torque-finder__head` (icon `torque-icon torque-icon--car torque-finder__icon` + `h2.torque-finder__title`),
`torque-finder__fields` (`torque-finder__field` = label `torque-finder__label` + select/input) and
`torque-finder__actions` (`button-1` / `button-2`). The row hides itself when it has no panel.

## Customising

Everything reads CSS custom properties defined in `:root` at the top of `Content/css/styles.css`. Override them in
the plugin's *Custom CSS* field, or in a small stylesheet of your own:

```css
:root {
  --torque-primary: #c8211b;        /* action colour: buttons, cart, sale, nav icons */
  --torque-primary-hover: #a3180f;
  --torque-on-primary: #ffffff;
  --torque-ink: #1b1e22;            /* charcoal bars: topbar, nav, buy panel, footer */
  --torque-ink-2 / --torque-ink-3, --torque-on-ink, --torque-on-ink-muted
  --torque-accent: #ffc21a;         /* signal: stars, counters, NEW, hazard stripe */
  --torque-bg / --torque-surface / --torque-surface-2 / --torque-border
  --torque-text / --torque-text-muted / --torque-link
  --torque-radius-sm / -md / -lg, --torque-cut (chamfer size, 0 = none)
  --torque-font / --torque-font-heading / --torque-font-mono
  --torque-container: 1440px;       /* page width */
  --torque-grid-min: 300px;         /* minimum product card width (4 per row at 1440) */
}
```

Classes on `<html>` (set by the plugin, or by hand): `torque-preset-ignition|coolant|asphalt|racing` (redline is the
default), `torque-sticky-header`, `torque-container-1280|1600|full`, `torque-corners-sharp|rounded`,
`torque-font-din|heavy|system`, `torque-grid-3|5`, `torque-hide-payments`.

Images: replace `Content/images/logo.png` (or upload a logo in General settings), the payment marks in
`Content/images/payments/*.svg` (neutral text badges - use the official marks your payment provider allows), and
the icons in `Content/images/icons/*.svg` (24 x 24, used as CSS masks). `tread.svg` is the tyre-tread texture.

## Files

```
theme.json, preview.jpg, README.md
Content/css/styles.css   all styles (tokens, presets, components, pages, finders, fitment, plugin skins, RTL)
Content/css/print.css    printed order details
Content/js/torque.js     sticky header, drawer, mega menu, counters, back to top, mobile buy bar,
                         part-number copy buttons, Garage (last vehicle searched), size finders (no dependencies)
Content/images/          logo, tread texture, icons (85), payment marks, loading spinner
Views/                   the overrides listed above
```

## Notes

- No web fonts are downloaded. Headings use Bahnschrift (Windows), DIN Condensed / Avenir Next Condensed (Apple),
  Roboto Condensed or Arial Narrow, whichever the device has.
- The Garage remembers only the last Year / Make / Model searched, in this browser (`localStorage`). A garage with
  several vehicles per customer account needs a plugin (zone `torque_header_garage`).
- The plugin writes a small inline `<style>` (custom colours, custom CSS) into the head. A store with a strict
  Content-Security-Policy must allow it (nonce or `style-src 'unsafe-inline'`). The presets need no inline code.
- "Powered by nopCommerce" stays in the footer as the nopCommerce licence requires, unless the store has a
  copyright removal key.
- "Designed by FoxNetSoft" (a `nofollow` link) can be removed with *Hide theme developer* on the plugin's
  configure page, card Footer.

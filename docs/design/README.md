# Orchideskit desktop design

Make the collection as easy to scan as a plant register. Lead with the orchid’s name, align the ID in a predictable place and make the next action obvious. Give the window its character with one orchid mark and a purple primary action.

**Orchideskit** is the local-first Windows 11 and Linux app. **Orchinest** is the source of the visual identity. Share the mark, color roles and tone, not a second product name, sign-in prompt, sync promise or marketing copy.

[App.axaml](../../src/Orchideskit/App.axaml) defines the Fluent palette, text and interaction brushes. [MainWindow.axaml](../../src/Orchideskit/MainWindow.axaml) shows how to use them. Reuse shared resources in new views and keep palette changes central.

## Desktop direction

**B — Workspace is the default for [M1.5](../milestones/01.5-desktop-experience.md).** Keep the collection in reach while the selected plant’s details, notes and timeline take priority. Use one profile editor rather than a row of field-specific commands. The workspace must also work in a narrow window and look finished without any photographs.

| Reference | Role | Timing |
| --- | --- | --- |
| [B — Workspace](sketches/b-workspace.webp) | Everyday browsing, editing and history for one plant | M1.5, default |
| [A — Table](sketches/a-native.webp) | Optional view for comparing details across plants | After M1.5, not yet scheduled |
| [C — Gallery](sketches/c-gallery.webp) | Browse bloom photos and compare different flowerings | M2, alongside the workspace |

[Open the self-contained comparison viewer](sketches/index.html) in a browser to switch between all three sketches offline. They use fictional records and illustrate future features. Follow the hierarchy and workflows, not every pixel, shortcut or control shown. In particular, the photos in B are **not** an M1.5 requirement.

### M1.5 workspace and event editor

[Open the offline sketches](sketches/m1.5-workspace.html) in a browser. Switch between **Workspace** and **Event editor**, then choose **Regular** or **Narrow**. The size menu also includes the app’s current default and minimum. Change size, text or theme with a draft open. The preview uses fictional records in memory; **Reset** or reload discards all changes. Dimmed actions aren’t part of these sketches.

- **Workspace** starts on the chipped-pot `Vanda Blue` #124. Compare #123. At regular width, arrows change the profile and Enter or double-click focuses its heading. At narrow width, open a row and use **My orchids** to return to the same search and row.
- **Add event** starts with one plant. **Event editor** in the preview bar opens a three-plant fertilizing example instead. Check the recipients, try **Fail next event save**, retry and expand the confirmation to see which IDs changed. For a division, try **Add child** in one mother’s history after saving.

These are proposals for the [collector review](../milestones/01.5-desktop-experience.md#first-design-review), not approved interaction rules.

## Collection layout

- **Header:** a compact mark beside “My orchids”, with the count secondary. No banner. Use one prominent action for the current task; keep alternatives such as Cancel visually quieter.
- **Entry:** align the name field with the start of the list. Let the field expand and the button size to its label. If space runs out, put the action below the field rather than shrinking text or clipping the verb.
- **Rows:** keep one scrollable list in the remaining space. In an Avalonia `Grid`, reserve a narrow leading column for the selection marker, then use `*,Auto` for a wrapping name and a trailing, aligned `#ID`. The marker stays when focus moves; the outline follows focus. Keep the ID legible even when the name spans lines or the row is selected. Use spacing or a subtle separator instead of a card per plant.
- **Rhythm:** use device-independent pixels (DIPs). Start with 4 for tight label spacing, 8 between related controls, 12 between groups and 24 at the window edge. Preserve Fluent control padding, hit areas and focus outlines. Let content grow with text size.

## Color by role

These are **opaque reference pairs** from the Orchinest palette and its dark mark. Ratios use WCAG relative luminance, rounded to two decimals. The first color is the foreground.

| Role | Light | Dark |
| --- | --- | --- |
| Text on canvas | Deep Slate `#1a202c` on Cloud White `#f7fafc` · 15.57:1 | Cloud White `#f7fafc` on Deep Slate `#1a202c` · 15.57:1 |
| Primary action | Cloud White `#f7fafc` on Royal Purple `#6b46c1` · 6.12:1 | Deep Slate `#1a202c` on petal lilac `#c084fc` · 6.18:1 |

- Keep Vibrant Violet `#9333ea` in the petals. Don’t introduce a competing secondary action color.
- Emerald `#10b981` suggests success and Amber `#f59e0b` draws attention. Against Cloud White they reach only **2.42:1** and **2.05:1**. Use them there only as decoration alongside explicit, high-contrast text. On Deep Slate the dark mark’s `#34d399` and `#fcd34d` reach 8.49:1 and 11.32:1. Keep errors distinct from warnings and explain them in words.
- Prefer Fluent theme brushes via `{DynamicResource …}` and `Classes="accent"`. Put new shared roles in light and dark theme resources, never literal colors in row templates. Preserve system accessibility preferences over branding.
- Check the **actual** foreground and background after opacity and overlays, including hover, pressed, selected and focused states. Require at least 4.5:1 for text, including IDs and hints, and 3:1 for meaningful icons, essential control boundaries and focus indicators against adjacent colors. Never encode state by color alone.

## Type and imagery

Use the platform UI font for names, fields, buttons and messages. Start with Fluent body text (about 14 DIPs), regular for content, semibold for emphasis, and a single 24–26 DIP semibold view title. Use alignment and weight, not faint text, to make IDs secondary.

If branded fonts are introduced, use Playfair Display 700 for a wordmark or 600 for an occasional display title, and Inter 400/600 for UI. Don’t assume either font is installed or fetch fonts at runtime. Package licensed files locally and verify fallback glyphs and native builds.

| For light backgrounds | For dark backgrounds |
| --- | --- |
| ![Orchinest light-surface mark](orchinest-on-light.svg) | ![Orchinest dark-surface mark](orchinest-on-dark.svg) |

The SVGs are the source artwork. The app draws the same five circles with Avalonia shapes and theme brushes so it scales offline without an SVG library. When changing the artwork, compare the rendered header against both masters. Choose by the surface behind the mark. Preserve the square 64×64 viewBox, transparent margin, overlapping petals and gradients. Check at the intended size on both platforms. Don’t stretch, recolor or repeat the mark in rows. For actions, use consistent monochrome glyphs with clear labels instead of the logo or emoji. Keep motion optional and respect reduced motion.

## Voice

Use short, sentence-case verbs and name the object when it helps: “Add orchid”, “Rename”, “Save changes”. Put the next step where the collector needs it. For example:

| Situation | Example |
| --- | --- |
| First use | Add your first orchid to start your collection. |
| No matches | No orchids match this search. Try another name or clear the search. |
| Blank name | Enter an orchid name. |
| Failed rename with draft retained | Couldn’t rename Vanda #12. Try saving again. |

Use the [Orchideskit UI skill](../../.agents/skills/orchideskit-ui/SKILL.md) to check a flow or review a change.

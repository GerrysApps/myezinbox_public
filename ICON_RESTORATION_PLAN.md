# PNG icon restoration plan

Status: implemented on 2026-11-27. The 15 established PNG mappings are restored. Label keeps its existing Fluent glyph because there is no matching PNG pair. Existing image files and unrelated local changes were preserved.

The restoration used the current working files and Git history as a reference, without reverting whole files.

## Findings before implementation

- There are 16 Fluent icon controls: six in `MainToolbar.xaml`, nine in `EmailTop.xaml`, and one in `EmailAccount.xaml`.
- Fifteen have an established PNG mapping. The newer Label button has no named PNG counterpart.
- Commit `aab1803` contains the previous PNG markup and working email-header image swapping. The following icon conversion is in `d8d42ce`.
- Main-toolbar hover handlers remain connected, but `SwapMouseImage` is empty. It was already empty in the previous PNG version, so toolbar colour swapping needs an explicit implementation.
- Email-header PNG swapping is commented out. Only the book's font-glyph swapping remains active.
- The AI timer still calls those hover handlers every 500 ms. Because robot swapping is disabled, those calls currently cannot change its appearance.
- `_StartFlashIcon` attaches another timer handler on every invocation. Restore blinking with one handler and reliable stop/reset handling, including failed compose/reply requests.
- `HardMail.csproj` references missing `images\_ok`; the actual file is `_ok.png`. `_compose.color.png` and `_settings.color.png` exist but are not registered as WPF resources.

## Asset mapping

All filenames below are relative to `images/`.

| Location/control | Normal image | Hover image |
| --- | --- | --- |
| Toolbar: Download | `dowload.png` | `dowload.color.png` |
| Toolbar: Compose | `_compose.png` | `_compose.color.png` |
| Toolbar: Search/Filter | `_search.png` | `_search.color.png` |
| Toolbar: Address book | `_address-book.png` | `_address-book.color.png` |
| Toolbar: Settings | `_settings.png` | `_settings.color.png` |
| Toolbar: Help | `_help.png` | `_help.color.png` |
| Email: Reply | `_reply.png` | `_reply.color.png` |
| Email: Send | `_send.png` | `_send.color.png` |
| Email: Edit | `_edit.png` | `_edit.color.png` |
| Email: Save | `_save.png` | `_save.color.png` |
| Email: Cancel | `_cancel.png` | `_cancel.color.png` |
| Email: AI | `_robot.png` | `_robot.color.png` |
| Email: Delete | `_trash.png` | `_trash.color.png` |
| Settings: Remove account | `_trash.png` | `_trash.color.png` |
| Email: Read/Close | Book state table below | Book state table below |
| Email: Label | Existing Fluent label glyph retained | No PNG pair available |

Keep the existing `dowload` spelling during restoration. Search/Filter historically used `_search.png`, rather than `_filter.png`.

## Behaviours to preserve

### Book icon

The previous behaviour previews the opposite action on hover:

| Email open | Pointer over book button | Image |
| --- | --- | --- |
| No | No | `_book.closes.png` |
| No | Yes | `_book.opens.png` |
| Yes | No | `_book.opens.png` |
| Yes | Yes | `_book.closes.png` |

Refresh this image after open/close changes as well as mouse enter/leave, so a click does not leave the image stale under the pointer. Use the existing open state; do not add another state flag.

### AI and visibility

- Alternate the two robot images every 500 ms while AI runs. Give busy flashing precedence over hover; restore the appropriate hover/normal image when work finishes.
- Register the timer handler once, stop/reset it on success or failure, and handle control/window teardown. Repeated requests must not accumulate handlers.
- Preserve the existing distinction between the clickable AI button and the separate `AIFlag` processed marker, including its highlight treatment.
- Preserve all button visibility rules for collapsed/expanded mail, compose, reply, editing, processed mail, short messages, and mailbox context. In particular, retain `Hidden` where it reserves space and `Collapsed` where it removes space.
- Preserve the existing toolbar fade and settings/account visibility rules.

## Completed implementation

1. **Resources:** fixed `_ok.png` and registered `_compose.color.png` and `_settings.color.png`. `Utils/IconImages.cs` provides frozen, cached sources keyed by exact resource path. XAML and hover/timer updates share this cache.
2. **Main toolbar:** restored six PNG Images and their normal/hover mappings, preserving button names, events, text, tooltips, fade container and layout. This stage built successfully before the email-header work.
3. **Email header:** restored eight named Images, source swapping and all four book states. Every existing open/close entry point refreshes the book image, including while the pointer stays over it. Label retains its current glyph and menu.
4. **AI flashing:** one `DispatcherTimer` in `EmailTop` alternates robot images every 500 ms. Busy flashing takes precedence over hover, and stopping restores the current hover state. Unloading stops and resets it. Manual received-mail, compose/reply and automatic processing use request guards and `finally` cleanup; failed/cancelled requests restore button enablement. Closing a view also dismisses its pending prompt. Timer ticks never change visibility. Successful received-mail processing updates the in-memory processed flag as well as the database.
5. **Account removal:** restored the trash PNG and its hover pair without changing removal logic.
6. **Verification and cleanup:** added the isolated `Tests/IconRestoration` harness and checked all resource paths. The seven unused candidates below still have no active C#/XAML references. No images were deleted.

For sizing, start with the historical 18-DIP icons and existing `Fant`, pixel-snapping, and layout-rounding settings. Preserve aspect ratios: the send images are 64 x 52, while most icons are 64 x 64. Check spacing against the current layout rather than restoring old window dimensions.

## Images that need no restoration mapping

The images folder contains 35 top-level PNGs, 62 archived PNGs, and 14 grayscale PNGs. All 35 top-level PNGs decoded successfully during inspection.

- The mapped controls use 28 distinct existing PNGs, including both book states and all hover pairs.
- Seven top-level files are outside those mappings: `_book.closes.color.png`, `_composes.png`, `_filter.png`, `_ok.png`, `_receive.png`, `envelope.png`, and `Logo.png`. They are candidates for later review, not confirmed deletions.
- `images/archive/` and `images/gray/` have no active application references found in the inspected C#/XAML. Retain them while restoring and choosing any missing artwork.
- Address-book and Settings window title icons already use PNGs. Keep those references.
- The browser's four navigation buttons use the separate Segoe MDL2 font and have no historical PNG mapping identified. Treat replacement artwork for those as a separate choice.

## Verification

Completed:

- Debug x64 application build succeeded with zero errors; existing compiler warnings remain.
- The isolated WPF harness exercises cached/decoded resources, six toolbar hover pairs, email/action and account-removal pairs, all book states and repeated changes under the pointer, editing/compose/reply visibility, the processed marker, repeated timer runs, busy/hover precedence, preservation of collapsed/hidden actions and unload cleanup.
- All 163 harness checks passed, including verification of the 28 mapped PNGs plus `_ok.png` in the built application's WPF resources.
- Offscreen UI samples were rendered and visually reviewed at 100%, 125%, 150% and 200%. Icons are aligned, unclipped and retain their aspect ratios. These renders do not replace checks on physical displays at those settings.

Remaining manual application checks:

- Confirm hovers and book clicks in the running application alongside its toolbar fade and tooltips.
- Check collapsed/expanded mail, editing/save/cancel, compose/reply and mailbox changes with the real browser for visibility and unwanted layout movement.
- Check live AI processing twice on the same view, success and failure for received mail and compose/reply, pointer movement during flashing, and closing the view during work.
- Check the processed AI marker and disabled buttons in the running application.
- Inspect icon sharpness, aspect ratio, and alignment at 100%, 125%, 150%, and 200% display scaling.

The harness uses in-memory substitutes for mail data/settings and does not call AI services, send mail or remove accounts. Live AI success/failure and browser integration, mailbox switching, actual disabled-button appearance and physical display scaling remain manual checks.

# Deskloom 1.1 for Windows

Deskloom groups Windows desktop icons into labeled areas. It changes where Explorer displays icons and draws click-through borders. Your files, folders and shortcuts keep their names and locations.

## Start

1. Extract the ZIP into a folder and open **Deskloom.exe** from a normal Windows account. The app uses Windows Explorer and .NET Framework 4.8. No installer or administrator rights are needed. This build is unsigned.
2. Choose **Purpose**, **Icon color**, **File type**, **Custom**, or one of your own group sets. Each mode keeps its own areas and rules. Click **+** next to Custom to create another set.
3. **Hold the eye button** to see the original positions from the latest scan. Press **F5** to rescan after adding or moving desktop items.
4. Click **Apply layout** to reposition icons on the selected display. If Windows has **Auto arrange icons** enabled, right-click the desktop and turn it off under **View** before arranging. Deskloom leaves your Explorer settings alone.
5. **Undo desktop** restores the previous positions and areas, even after a restart. **Saves** holds earlier layouts. Both leave the Layout tab's draft available for editing. Use the small curved arrows or **Ctrl+Z** and **Ctrl+Y** for changes to the draft.

Closing the editor after applying areas leaves Deskloom in the system tray. Double-click the tray icon to reopen it. Right-click to hide or show all borders, undo the last application, or exit. **Exit** removes the borders and leaves the icons where they are. Use **Undo desktop** first if you want the previous positions back. Reopening Deskloom redraws saved borders when the display matches. It never moves icons on launch.

## Save a layout and return to it

Deskloom keeps a protected **Original desktop** save for each display and screen configuration from the first scan in version 1.1. Upgrading cannot reconstruct an earlier desktop that was never recorded. An existing version 1.0 Undo record remains usable. The app also saves the current desktop before each change from Apply, Restore or Undo. These saves remain on this PC across restarts.

1. Choose **Saves → Save desktop** for an exact copy of current Windows icon positions and applied areas. Choose **Save preview** for a named copy of the draft from Layout. **Ctrl+S** saves the draft from Layout or Items and the current desktop from Saves.
2. Choose any save on the left to review its positions, missing entries and new icons. **New items** lets you choose the center, right side or left side. New entries appear with a gold outline. The original icon positions take priority. Deskloom searches outside saved areas first and uses other open grid spaces if necessary. If nothing fits, it blocks the restore.
3. Click **Apply restore** to change this display. You can return to the previous arrangement with **Undo desktop** or the **Before restore** entry. **Copy groups** creates an editable group set from saved areas, rules and pins. The pencil and trash buttons let you rename or delete saves. The original is protected from deletion.
4. A missing or renamed entry is skipped. An icon with the same desktop name and location can match a previous entry. Saves track icon placement only. They cannot recover a deleted document or an older version of its contents. If the monitor arrangement, resolution, taskbar work area or icon spacing has changed, restore the earlier configuration for exact recall.

After applying an area layout, press **F5** to include new files in that layout's preview. They use the selected free space unless a manual pin or custom rule assigns them. Drag them to a group or use **Items → New items**. To use the automatic categories immediately on refresh, enable **Settings → New desktop items → Group new files on refresh**. Refresh does not move icons. Click **Apply layout** to commit your preview.

## Create several custom grouping options

Click the **+** at the end of **Group by**. Name your set, for example Work, Studio or Games. Start empty or choose **Copy the current groups, rules and pins**. Switch sets using their names beneath the grouping controls. Use **…** for the complete list, renaming and deletion. Each custom set has separate areas on each display. Up to 128 named sets are supported.

In a set, use **Add group** to name another area and edit its rules. You can draw rectangles or trace an outline instead. Each layout supports 32 areas. In **Rules** choose any combination of purpose, icon color, file type, name fragments and extensions. Any one match is enough. Manual pins override all rules. If more than one rule applies, the earliest matching area wins.

## Draw and personalize

- Choose **Lasso** above the preview. Press and drag a loop around icon centers. The preview highlights individual matches and shows a live count. Release to close the trace, pin the enclosed icons and name the group. Press **Esc** to cancel. The freehand boundary keeps inward corners. A trace can cut through a rectangular area, while two traces must remain separate.
- Drag the colored **name tag** along any boundary. It turns to follow vertical sides. Right-click the tag to reset it. Drag an empty part of the area to move the whole outline. The four handles resize it. Freehand shapes retain their contours and captured positions when possible. Auto-fit rearranges rectangular areas only.

- Choose **Custom → Draw area** for a clean start. Drag around icons in the preview. You can also minimize other windows, then choose **Draw on desktop** to draw directly on the selected screen. The area captures icons whose centers are inside it. Press **Esc** to cancel.
- Click an area to edit its name. Drag an empty part of it to move the boundary or a white corner to resize. Leave space above the first row for the label. **Auto-fit** recalculates all area sizes from the Windows icon grid. Dragging or resizing freezes the area geometry.
- **Appearance** controls shape, border style, width, line and fill opacity, accent color and label font. The plus button opens the Windows color picker. **Copy style to all areas** preserves the individual colors. At high fill opacity the desktop layer leaves clear space for icon cells.
- To correct a group, drag an icon into an area or choose a destination in **Items**. The assignment is pinned for that mode. To undo a pin, use the pin button in Items or right-click the preview icon and choose **Use automatic rule**. Choose **Leave in place** in Items to exclude an icon from a layout.
- The **Rules** tab accepts comma-separated fragments of the displayed name or extensions such as `report, .pptx, .pdf`. Matching ignores case. Renaming an automatic area preserves its category. Existing unassigned icons stay put.
- **Ctrl+F** opens item search. Filter the list to find pins, unassigned items or icons that need more space. Add or enlarge areas, or use Auto-fit, if any assigned icons do not fit. Apply is blocked for overlapping areas and overflow.
- On multiple displays, select the display below the preview. Apply works on that display only. Undo reverses the latest change across all displays. Earlier save points are available separately for each display.

## Settings and portability

**Settings → Language → 简体中文** changes the interface and default category labels. **Preview background** can use the current Windows wallpaper when available. The default Dusk landscape is confined to the editor.

Use **Settings → Export** to save a JSON file with your named group sets, layouts, freehand shapes, tag positions, colors, fonts, rules, manual pins, language and placement preferences. **Import** loads the file into the editor for review. Use **Ctrl+Z** to undo an import or **Apply layout** to use it. Custom area names and rule text appear in exported JSON. Manual pins use hashed identifiers and follow matching desktop entries on another PC. A missing font can fall back to a local font.

Deskloom saves preferences in `%LOCALAPPDATA%\Deskloom\settings.json`. The active borders and last undo record are separate in `desktop.json` and stay on this computer. Automatic and named saves are stored in the adjacent `Saves` folder and are excluded from settings exports. The app runs locally with no account, telemetry, startup registration or network service. To uninstall, exit from the tray and remove the executable. Keep the local data folder until you no longer need Undo.

Purpose grouping uses names and file types, so some shortcuts will land in **Tools & more**. Color grouping estimates the strongest hue in the Windows icon. Mixed display scales, custom desktop shells and Explorer policies can affect positioning. Refresh the preview after changing a monitor or icon size. If Windows rejects an arrangement, Deskloom attempts to restore the saved positions.

## 简体中文快速入门

**1.1 版新增功能**

- **布局存档**。首次读取每个显示器配置时，软件会保留受保护的“初始桌面”。应用、恢复和撤销前也会自动保存。点击 **存档 → 保存桌面** 可记录当前 Windows 图标位置，点击 **保存预览** 可保存正在编辑的草稿。选择存档并查看预览后，点击 **应用恢复**。存档只记录位置与区域，无法恢复已删除文件的内容。
- **新增项目**。恢复时先保留原有图标位置，新增图标以金色轮廓标识，可选择放在中间、右侧或左侧的空位。缺失项目会跳过。空位不足时暂停恢复。应用布局后按 **F5** 刷新，新增文件也会优先放在空白区域，已固定或符合自定义规则的项目除外。可在 **设置 → 新增桌面项目** 中开启自动归类。刷新后仍需点击应用。
- **多套自定义分组**。点击分组方式末尾的 **＋**，新建空白方案或复制当前方案。点击方案名称可切换，点击 **…** 可重命名或删除。每套方案可用 **添加分组** 建立多个区域，按用途、图标颜色、文件类型、名称或扩展名匹配。固定项目优先，然后按区域创建顺序匹配任一条件。
- **自由圈选**。点击 **自由圈选**，按住鼠标沿图标外围描绘。图标中心落在圈内时就会被选中。松开即可闭合轮廓并创建分组，按 **Esc** 取消。自由区域可从矩形中划出，但两个自由区域不能重叠。拖动彩色标签可以沿边界移动，右击标签可以重置。

1. 解压后双击 **Deskloom.exe**，在 **Settings → Language** 中选择 **简体中文**。
2. 选择 **用途**、**图标颜色**、**文件类型** 或 **自定义**。若要手动框选，请选择 **自定义 → 绘制区域**，或将其他窗口最小化后使用 **在桌面绘制**。按 **Esc** 取消绘制。
3. 点击区域可编辑名称、外观和归类规则。拖动空白处可移动区域，拖动白色角点可调整大小。拖入图标即可固定，也可按 **Ctrl+F** 搜索并更改归类。按住眼睛按钮可对比上次读取的桌面位置。
4. 确认预览后点击 **应用布局**。程序仅调整当前显示器的图标位置，文件路径不变。若开启了自动排列，请右击桌面，在 **查看** 中取消 **自动排列图标**。图标放不下时可扩大区域或选择 **自动布局**。
5. **撤销桌面更改** 可还原上一次应用前的位置，重启后仍可使用。**Ctrl+Z** 和 **Ctrl+Y** 用于撤销或重做预览编辑。按 **F5** 刷新桌面。
6. 可在 **设置** 中导入或导出 JSON 配置。应用布局后，关闭编辑器会保留托盘图标。右击托盘图标可以隐藏区域或退出。退出后图标保持当前位置，如需复原请先撤销。

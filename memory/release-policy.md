# 发布 / 导出规则（最重要的记忆之一）

## 默认：不导出

用户**没有明确说**「导出」「打包」「出 exe / release」时：

- ❌ 不要运行 `godot_export_project`
- ❌ 不要运行 `tools/package_release.ps1`
- ❌ 不要更新 `release/`、根目录的 `柏林之路.exe`、`柏林之路.pck`、`data_road_to_berlin_windows_x86_64/`
- ✅ 验证用：Godot 编辑器运行、`godot_run_headless`、`tests/*.tscn`、静态测试

「帮我实现 / 修复这个」只代表改代码或场景，**不代表要出包**。

## 只有用户明确要求时才导出

用户说「导出」「打包」「给我 exe / release」后，才：

1. `godot_export_project`（preset「柏林之路」）
2. `tools/package_release.ps1 -OutDir release`
3. 按 `docs/EXPORT.md` 核对 exe / pck / `data_*` / 8 个散装 ini
4. 跑一次 `release\柏林之路.exe --headless --quit-after 150` 确认启动

## 其他相关约定

- 用户会自己在编辑器里改 `.tscn`；修改场景前提醒「场景 → 重新加载已保存的场景」。
- 不删除 `user://save.cfg`、`cards/`、`assest/` 素材与旧构建；要动先备份并说明。
- 导出相关已知坑见 `docs/EXPORT.md` 与 `docs/BUGS.md` #76~#78。

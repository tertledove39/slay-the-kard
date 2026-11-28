# User Profile

> This file describes the user you serve. Update it as you learn more.

## Name

（未提供；用中文交流即可。）

## Preferences

- **用中文回复**，直接说结论与改动，少寒暄。
- **不要主动导出 / 打包 release**：除非用户明确说「导出」「出包」「给我 exe / release」，
  否则不要运行 `godot_export_project`、`tools/package_release.ps1`，
  也不要更新 `release/` 或根目录的 `柏林之路.exe` / `.pck` / `data_*` 目录。
  「实现 / 修复 / 改代码」不等于「导出」；验证优先用编辑器运行、`godot_run_headless` 和测试场景。
- 用户会自己在 Godot 编辑器里调整场景、素材与布局；动 `.tscn` 前提醒他
  **先「重新加载已保存的场景」**，避免编辑器把旧内存版本存回覆盖修改。
- 不要删除用户存档（`user://save.cfg`）、素材和旧构建；需要移动/清理时先备份并说明。
- 改动后说明「改了什么、怎么验证的、还剩什么风险」，不要只报「已修复」。

## Timezone

Asia/Shanghai

## Context

- 项目：`easikard_debug`（柏林之路），Godot 4.8-beta1 mono + C#/.NET 10。
- 用户既是开发者也是策划，会手工改场景/卡牌数据；对导出产物、卡图、设置界面和过场动画很敏感。
- 已知坑：4.8 导出版 `FileAccess.FileExists` 看不到 `.png/.tscn` 等导入资源；
  导出版不要用 `System.IO` 写 `user://` 临时文件；`ini` 读取走 `GameData.Resolve`。

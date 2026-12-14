# MIMO 声音工坊

调用小米 MiMo 语音接口的 Windows 桌面程序，基于 .NET Framework 4.8 + WinForms。

## 功能

- 声音库：内置 16 个中文预置声音（含播音、解说、广告、有声书等），双击可试听。
- 新建设计声音：用一段文字描述音色，调接口生成试听，满意后保存进声音库。
- 导入本地音频克隆：选一段 wav / mp3（≤10MB）作为音色样本。
- 声音库导入 / 导出：右键声音列表，可把用户自建声音打包成 `.mvoice` 迁移到其他电脑。
- 语音合成：选择声音 + 填入目标文本（上限 8000 字，界面显示实时字数进度条），可按语速、语调、心情微调。
- 底部音乐播放器风格控制栏：试听、播放/暂停、停止，自绘进度条可拖动定位。
- 生成历史：保留最近 50 条生成结果，可在「文件 → 生成历史」查看、播放。
- 任意声音都以「复刻」方式合成：用该声音的样本作参考，保持音色一致。

## 使用

从 Releases 下载 `MimoSpeaker-x.x.x-portable.zip` 解压后运行 `MimoSpeaker.exe`，或自行构建后运行 `dist\MimoSpeaker.exe`。

- 左侧选择声音，右侧填目标文本，按需调整语速/语调/心情，点「生成」。
- 生成期间会停止并禁止播放；生成完成后载入播放器，按播放键试听。
- 新增声音：菜单「声音」→「新建设计声音」或「导入本地音频克隆」。
- 另存为：`Ctrl+S` 或菜单「文件」→「另存为最近语音」；在「另存为」按钮上点右键可直接把声音文件复制到剪贴板。
- 修改密钥：菜单「文件」→「设置 API Key」，弹窗内可点「测试」检查连通性。

## 数据目录

全部数据落在程序目录下的 `dist\data`（不写系统 C 盘）：

- `data\config.json`：API Key 配置
- `data\voices.json`：用户声音库
- `data\samples\`：用户声音样本
- `data\output\`：生成的语音（最多保留最近 50 条，超出自动清理最早）

内置声音在 `dist\presets\`，随程序打包。

## 构建

```sh
dotnet build -c Release
dotnet publish -c Release -o dist
```

## 接口

- 端点：`POST https://api.xiaomimimo.com/v1/chat/completions`
- 认证：请求头 `api-key` 或 `Authorization: Bearer <key>`
- 模型：
  - `mimo-v2.5-tts`：预置音色
  - `mimo-v2.5-tts-voicedesign`：文字描述设计音色
  - `mimo-v2.5-tts-voiceclone`：参考音频复刻音色
- 目标文本放在 `assistant` 消息，风格指令放在 `user` 消息；返回 `choices[0].message.audio.data`（base64 音频）。

## 开发者

明灯花月夜 · mdhyy.cn

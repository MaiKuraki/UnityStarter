# DataTable 校验

[English](README.md) | 简体中文

可选的 `data-table-validation` Step 会在依赖它的内容或 Player Step 之前运行
DataTable Pipeline 的 `check` 命令。生成表与 Workbook、Schema、Toolchain 或生成
Receipt 不一致时，该 Step 会阻止构建。

该 Step 不生成 DataTable 产物。构建需要新的生成表时，先执行 DataTable Pipeline
的 `generate` 命令。Launcher 命令参考由 DataTable 仓库维护。

## 前置条件

- DataTable Pipeline Launcher 位于 Unity 项目根目录下，或位于可访问的同级目录。
- 所选 Profile 已有完成的生成 Receipt。
- Launcher 支持 `check --profile <name>` 命令。
- 项目同时构建 Windows 和 macOS/Linux 时，应提供 `.bat` 与 `.sh` 两个 Launcher。

## 配置资产

从以下菜单创建可选配置：

```text
CycloneGames/Build/Validation/Data Table
```

启用的构建节点可以留空 Configuration。此时 Step 使用以下默认值：

| 字段 | 默认值 | 规则 |
| --- | --- | --- |
| `Profile` | `client` | 传给 `check --profile` |
| `Launcher Relative Path` | `../DataTable/Luban/gen_code_bin_to_project_lazyload` | 相对 Unity 项目根目录，不包含 `.bat` 或 `.sh` |
| `Timeout Seconds` | `600` | 小于 1 时使用默认值 |

Inspector 会解析两个平台的 Launcher。当前平台 Launcher 缺失时阻止构建；其他平台
Launcher 缺失时显示警告。

## 构建节点接线

1. 在 Profile 中添加 `data-table-validation` 构建节点。
2. 默认值不符合项目布局时，创建或分配 `DataTableValidationConfiguration`。
3. 添加从 `asset-content` 到 DataTable 构建节点的 `Required` Dependency。
4. 构建包含 Player 时，保留 Content 到 Player 的 Dependency。

执行顺序如下：

```text
data-table-validation
asset-content
player
```

Content-only 和 Full Player 构建可以复用同一个校验构建节点。

## 执行

Step 解析当前平台的 Launcher，并追加平台扩展名。实际命令为：

```text
<launcher>.bat check --profile <profile>   # Windows
<launcher>.sh check --profile <profile>    # macOS 或 Linux
```

Process 工作目录是 Launcher 所在目录。Step 同步读取 stdout 与 stderr，并应用
`Timeout Seconds`。超时后 Step 会停止子进程并判定校验失败。

## 成功与失败

Launcher 在超时前返回退出码 `0` 时，Step 成功。`check` 不修改生成产物。

以下情况会使构建失败：

- 当前平台 Launcher 缺失；
- Launcher 路径是绝对路径，或包含 `.bat`、`.sh`；
- Process 未在超时前结束；
- `check` 返回非零退出码；
- 子进程无法启动。

失败信息包含捕获的 stdout 与 stderr。生成状态过期时，先执行
`pipeline generate --profile <name>`，再重试构建。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Launcher 缺失 | 把 `Launcher Relative Path` 设置为项目相对路径，并省略扩展名 |
| 当前 Host 被阻止 | 恢复当前构建 Host 使用的 `.bat` 或 `.sh` |
| 其他 Host 出现警告 | 在该 Host 上构建前恢复对应 Launcher |
| 超时 | 调整 `Timeout Seconds`，或检查 DataTable Pipeline 命令 |
| `check` 返回非零 | 读取捕获输出，重新生成 Profile，再执行构建 |
| Receipt 后生成表发生变化 | 执行 `generate`，提交生成产物与 Metadata，再执行构建 |

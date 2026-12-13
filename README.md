# 西海岸宿舍电量查询

**[下载 Windows 版 EXE（v1.1.2）](https://github.com/Distance-CC/westcoast-electricity/releases/download/windows-v1.1.2-android-v1.3.2/westcoast-electricity-windows-v1.1.2.exe)** · **[下载 Android 版 APK（v1.3.2）](https://github.com/Distance-CC/westcoast-electricity/releases/download/windows-v1.1.2-android-v1.3.2/westcoast-electricity-android-v1.3.2.apk)** · **[下载源码 ZIP](https://github.com/Distance-CC/westcoast-electricity/archive/refs/tags/windows-v1.1.2-android-v1.3.2.zip)**

> [!IMPORTANT]
> **请勿频繁刷新电量，避免给学校查询服务器造成过大负担。** 建议将自动查询间隔设为 30 分钟或更长。若查询失败，请等几分钟再试，避免连续点击刷新。

中国海洋大学西海岸校区的宿舍剩余电量查询和低电量提醒工具。下载无需登录 GitHub。[查看所有版本](https://github.com/Distance-CC/westcoast-electricity/releases)

## 主要功能

- **选宿舍和电表**。连接校园网后，按校区、楼栋、房间选择。照明与插座、空调可分别选表，也可只查一项。一个房间有多块空调电表时，可选择自己隔间对应的终端。
- **分表查看余量**。两块电表分别显示剩余电量、供电状态和查询时间。部分查询失败时，成功的电表可单独更新，失败的电表保留上次成功读数并注明时间。Android 还展示剩余购电与赠电明细。
- **低电量提醒**。照明与插座、空调可分别设置阈值，范围 **0～10000 度**，最多三位小数。成功查询后，电量不高于该表阈值时触发提醒。持续低电量时，从上次提醒起算，达到设定间隔并在下一次成功查询仍低时再提醒。两端的重复提醒间隔均可设为 **1～10080 分钟**。
- **本机保存**。宿舍选择、查询和提醒设置、上次成功读数与提醒记录保存在本机。

| 平台 | 查询与提醒 |
| --- | --- |
| Windows | 支持立即刷新和自动监测，查询间隔可设 **1～10080 分钟**。低电量时在右下角弹窗，可在主窗口或托盘测试提醒。关闭窗口后可从托盘恢复，支持登录 Windows 后自动启动。 |
| Android | 支持手动刷新和后台检查，后台查询间隔可设 **15～10080 分钟**，实际时间由 Android 调度。允许通知后可接收低电量提醒，支持测试通知及查看上次后台检查和提醒状态。 |

## 安装和使用

1. **下载安装。** Windows 10/11 下载 EXE 后双击运行，无需安装。Android 8.0 及以上下载 APK 后在手机上打开，按系统提示安装。
2. **连接校园网并选择宿舍。** 点击「选择校区 / 宿舍楼 / 房间」，选中西海岸校区、自己的楼栋和房间，确认电表后点击「保存宿舍」。若列出了多个空调终端，请选择自己所在隔间对应的电表。保存后可查看剩余电量（度）。
3. **设置低电量提醒。** 两端都可以分别设置照明插座和空调的阈值，以及查询和重复提醒间隔。Windows 保持「自动监测」开启，可点「测试右下角提醒」确认弹窗。Android 点击「开启后台提醒」并允许通知，可点「发送测试通知」确认。

查询需要能访问学校内网的网络。

## 构建

**Windows**（Windows 10/11，.NET Framework 4.8）

```powershell
Set-Location desktop
.\build.ps1
```

生成文件为 `desktop/dist/西海岸宿舍电量查询.exe`。

**Android**（在 Windows 上构建，支持 Android 8.0 及以上）

需要 Python 3.9 或以上、JDK 17 或以上。将 `JAVA_HOME` 或 `OUC_JDK` 指向 JDK 根目录。

```powershell
Set-Location android
python prepare_tools.py
python build.py
```

`prepare_tools.py` 下载并校验所需的 Android SDK 工具。首次构建会在本机的 `android/signing/` 生成签名密钥。用自行生成的签名构建 APK 时，需要与设备上已有版本使用同一签名才能覆盖安装。生成的 APK 位于 `android/dist/`。

## 测试

`fixtures/` 提供合成目录和电量响应，可离线运行解析和提醒逻辑测试。在仓库根目录执行：

```powershell
$exe = Resolve-Path .\desktop\dist\西海岸宿舍电量查询.exe
Start-Process $exe -ArgumentList '--dorm-test', 'desktop/dist/test-dorm', 'fixtures' -Wait
Start-Process $exe -ArgumentList '--test', 'desktop/dist/test-reading.txt', 'fixtures/readings.json' -Wait
```

Android 的主机测试需要 [org.json 20240303](https://repo.maven.apache.org/maven2/org/json/json/20240303/json-20240303.jar)。将 JAR 保存为 `android/tools/json-test.jar`，再运行 `python android/tests/run_delivery_host.py`。该测试使用模拟的 Android 通知服务。

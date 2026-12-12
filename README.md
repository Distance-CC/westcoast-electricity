# 西海岸宿舍电量查询

**[下载 Windows 版 EXE（v1.1.1）](https://github.com/Distance-CC/westcoast-electricity/releases/download/windows-v1.1.1-android-v1.3.1/westcoast-electricity-windows-v1.1.1.exe)** · **[下载 Android 版 APK（v1.3.1）](https://github.com/Distance-CC/westcoast-electricity/releases/download/windows-v1.1.1-android-v1.3.1/westcoast-electricity-android-v1.3.1.apk)**

> [!IMPORTANT]
> **请勿频繁刷新电量，避免给学校查询服务器造成过大负担。** 建议将自动查询间隔设为 30 分钟或更长。若查询失败，请等几分钟再试，避免连续点击刷新。

中国海洋大学西海岸校区的宿舍剩余电量查询和低电量提醒工具。下载无需登录 GitHub。[查看所有版本](https://github.com/Distance-CC/westcoast-electricity/releases)

## 安装和使用

1. **下载安装。** Windows 10/11 下载 EXE 后双击运行，无需安装。Android 8.0 及以上下载 APK 后在手机上打开，按系统提示安装。
2. **连接校园网并选择宿舍。** 点击「选择校区 / 宿舍楼 / 房间」，选中西海岸校区、自己的楼栋和房间，确认电表后点击「保存宿舍」。若列出了多个空调终端，请选择自己所在隔间对应的电表。保存后可查看剩余电量（度）。
3. **设置低电量提醒。** 两端都可以分别设置照明插座和空调的阈值，以及查询和重复提醒间隔。Windows 保持「自动监测」开启，可点「测试右下角提醒」确认弹窗。Android 点击「开启后台提醒」并允许通知，可点「发送测试通知」确认。

查询需要能访问学校内网的网络。Windows 关闭窗口后会在托盘继续运行。Android 后台查询最短间隔为 15 分钟，实际执行时间由系统安排。宿舍设置和提醒记录保存在本机。

## 构建

**Windows**（Windows 10/11，.NET Framework 4.8）

```powershell
Set-Location desktop
.\build.ps1
```

生成文件为 `desktop/dist/西海岸电量查询.exe`。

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
$exe = Resolve-Path .\desktop\dist\西海岸电量查询.exe
Start-Process $exe -ArgumentList '--dorm-test', 'desktop/dist/test-dorm', 'fixtures' -Wait
Start-Process $exe -ArgumentList '--test', 'desktop/dist/test-reading.txt', 'fixtures/readings.json' -Wait
```

Android 的主机测试需要 [org.json 20240303](https://repo.maven.apache.org/maven2/org/json/json/20240303/json-20240303.jar)。将 JAR 保存为 `android/tools/json-test.jar`，再运行 `python android/tests/run_delivery_host.py`。该测试使用模拟的 Android 通知服务。

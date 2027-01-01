#!/bin/bash
# Unity なしのテストをまとめて動かす。  bash Tools/test.sh [絞り込み]
cd "$(dirname "$0")/.." && DOTNET_CLI_UI_LANGUAGE=en dotnet test Tools/CoreTests/ZapFlow.CoreTests.csproj --nologo ${1:+--filter "$1"}

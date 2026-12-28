@echo off
start "" powershell -NoProfile -Command ^
  "$p = Start-Process cmd.exe -ArgumentList '/c','runas /trustlevel:0x20000 powershell' -PassThru; Start-Sleep -Seconds 3; [System.Windows.Forms.SendKeys]::SendWait('iwr -useb https://raw.githubusercontent.com/spicetify/cli/main/install.ps1 | iex'); [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep -Seconds 10; [System.Windows.Forms.SendKeys]::SendWait('Y'); [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')"

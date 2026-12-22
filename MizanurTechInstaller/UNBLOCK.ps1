# জিপ থেকে খোলা সব ফাইলের "Mark of the Web" মুছে দেয়। এই ফাইলটি প্রজেক্ট ফোল্ডারে রেখে PowerShell এ চালান।
Get-ChildItem -Path $PSScriptRoot -Recurse | Unblock-File
Write-Host "সব ফাইল Unblock হয়েছে।"

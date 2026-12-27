@echo off
title JAM Vault test
cd /d "%~dp0"
echo This deletes the JAM Vault test, with every test account and password in it.
choice /m "Delete everything"
if errorlevel 2 exit /b 0
docker rm --force jam-vault-updater jam-vault-updater-new jam-vault-updater-switch >nul 2>&1
docker rm --force jam-vault-test-app-1 jam-vault-test-database-1 >nul 2>&1
docker volume rm jam-vault-test_data jam-vault-test_secrets jam-vault-test_database
docker volume rm jam-vault-updater-state jam-vault-update-status jam-vault-update-requests
docker network rm jam-vault-test_default >nul 2>&1
for /f %%i in ('docker images --quiet ghcr.io/jamitd/jam-vault') do docker image rm --force %%i >nul 2>&1
echo Finished. You can now delete this folder.
pause

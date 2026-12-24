# Debian build

Run these commands on Debian or Ubuntu from the repository root:

```bash
sudo apt install dotnet-sdk-8.0 python3 python3-venv tesseract-ocr ffmpeg dpkg-dev
./scripts/linux/build-deb.sh
sudo apt install ./.build/triangulum-speech_1.1.0.1_linux-x64.deb
```

After installation, prepare the Python extraction and Edge TTS environment:

```bash
/opt/triangulum-speech/setup-backend.sh
```

The application uses Edge TTS online. It does not provide an offline voice engine on Linux. The Windows project and Windows build scripts are separate and are not modified by this build.

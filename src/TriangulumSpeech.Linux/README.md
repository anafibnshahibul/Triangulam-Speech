# Triangulum Speech for Debian

This is the Linux-only application. It uses Avalonia for the desktop UI, the shared Python extraction backend, `edge-tts` for online speech, and `ffmpeg` for WAV conversion.

The Windows WPF project remains independent. Build this project or use `scripts/linux/build-deb.sh` on Debian; do not use the Windows MSIX scripts for Linux.

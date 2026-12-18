# Third-Party Notices

## edge-tts

Triangulum Speech optionally uses `edge-tts` version 7.4.2, a community-maintained Python client for online speech synthesis. The project metadata identifies its license as `LGPL-3.0-only AND MIT`. The package is installed from the pinned dependency in `requirements.txt`; retain its bundled license files and `*.dist-info` metadata when provisioning or redistributing the Python runtime.

`edge-tts` is not an official Microsoft SDK. It connects to an online Microsoft Edge speech service; users must consent before their editor text is synthesized online. Availability and service terms may change.

## Other dependencies

The Python runtime also includes the packages pinned in `requirements.txt`. Preserve the license notices shipped with those packages. Tesseract and downloaded language data are provisioned separately; review their respective licenses before redistribution.

(() => {
  "use strict";
  document.documentElement.classList.add("js");

  const repository = "anafibnshahibul/Triangulam-Speech";
  const latestReleaseUrl = `https://api.github.com/repos/${repository}/releases/latest`;
  const fallbackReleaseUrl = `https://github.com/${repository}/releases/latest`;

  const themeButton = document.querySelector("[data-theme-toggle]");
  if (themeButton) {
    const root = document.documentElement;
    const themeColor = document.querySelector('meta[name="theme-color"]');
    const systemScheme = window.matchMedia("(prefers-color-scheme: dark)");
    const themeStatus = document.createElement("span");
    const themes = ["system", "light", "dark"];
    let theme = "system";
    let storageAvailable = true;
    themeStatus.className = "sr-only";
    themeStatus.setAttribute("aria-live", "polite");
    themeButton.after(themeStatus);

    try {
      const savedTheme = localStorage.getItem("triangulum-theme");
      if (themes.includes(savedTheme)) theme = savedTheme;
    } catch {
      storageAvailable = false;
      themeStatus.textContent = "Theme preference storage is unavailable; changes apply for this visit.";
    }

    function applyTheme(nextTheme, save = false) {
      theme = nextTheme;
      if (theme === "system") delete root.dataset.theme;
      else root.dataset.theme = theme;
      const systemPrefersDark = systemScheme.matches;
      if (themeColor) {
        themeColor.setAttribute("content", theme === "dark" || (theme === "system" && systemPrefersDark) ? "#080d18" : "#fbfaf7");
      }
      themeButton.textContent = `Theme: ${theme}`;
      themeButton.setAttribute("aria-label", `Color theme: ${theme}. Activate to change.`);
      if (!save) return;
      try {
        localStorage.setItem("triangulum-theme", theme);
        themeStatus.textContent = `Color theme set to ${theme}.`;
      } catch {
        storageAvailable = false;
        themeStatus.textContent = "Theme changed for this visit; the preference could not be saved.";
      }
    }

    applyTheme(theme);
    systemScheme.addEventListener("change", (event) => {
      if (theme === "system" && themeColor) {
        themeColor.setAttribute("content", event.matches ? "#080d18" : "#fbfaf7");
      }
    });
    themeButton.addEventListener("click", () => {
      const nextTheme = themes[(themes.indexOf(theme) + 1) % themes.length];
      applyTheme(nextTheme, true);
    });
    if (!storageAvailable) {
      themeButton.title = "Theme changes apply for this visit only.";
    }
  }

  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  if (!reduceMotion && "IntersectionObserver" in window) {
    const revealTargets = document.querySelectorAll(
      ".hero-copy, .hero-art, .platform-strip-inner, .section-heading, .feature-card, " +
      ".privacy-inner, .closing-cta, .page-hero, .about-main, .about-aside, " +
      ".privacy-detail, .download-panel, .download-aside, .support-grid > div, " +
      ".feature-detail, .guide-step, .guide-aside, .platform-card, .platform-footnote, " +
      ".faq-group, .faq-contact"
    );
    const revealObserver = new IntersectionObserver((entries, observer) => {
      entries.forEach((entry) => {
        if (entry.isIntersecting) {
          entry.target.classList.add("is-visible");
          observer.unobserve(entry.target);
        }
      });
    }, { threshold: 0.12 });

    revealTargets.forEach((target, index) => {
      target.classList.add("reveal");
      target.style.setProperty("--reveal-delay", `${(index % 4) * 65}ms`);
      revealObserver.observe(target);
    });
  }

  const menuButton = document.querySelector(".menu-toggle");
  const navigation = document.querySelector("#site-nav");
  if (menuButton && navigation) {
    menuButton.addEventListener("click", () => {
      const isOpen = menuButton.getAttribute("aria-expanded") === "true";
      menuButton.setAttribute("aria-expanded", String(!isOpen));
      navigation.classList.toggle("open", !isOpen);
    });
  }

  const platformSelect = document.querySelector("#platform");
  const architectureSelect = document.querySelector("#architecture");
  const architectureField = document.querySelector("#architecture-field");
  if (!platformSelect || !architectureSelect || !architectureField) return;

  const releaseName = document.querySelector("#release-name");
  const downloadResult = document.querySelector("#download-result");
  const assetTitle = document.querySelector("#asset-title");
  const assetDetails = document.querySelector("#asset-details");
  const downloadButton = document.querySelector("#download-button");
  const extraDownloads = document.querySelector("#extra-downloads");
  const installNote = document.querySelector("#install-note");
  const downloadStatus = document.querySelector("#download-status");
  let release;

  const platformOptions = {
    windows: { architectures: ["x64"] },
    debian: { architectures: ["x64", "arm64"] },
    arch: { architectures: ["x64"] },
    appimage: { architectures: ["x64", "arm64"] },
    flatpak: { architectures: ["x64"] }
  };

  function currentArchitecture() {
    return architectureSelect.value;
  }

  function matchingAsset(pattern) {
    return release.assets.find((asset) => pattern.test(asset.name));
  }

  function assetLink(asset, text) {
    const link = document.createElement("a");
    link.href = asset.browser_download_url;
    link.textContent = text || asset.name;
    link.setAttribute("download", asset.name);
    return link;
  }

  function setUnavailable(message) {
    assetTitle.textContent = "Download unavailable";
    assetDetails.textContent = message;
    downloadButton.href = fallbackReleaseUrl;
    downloadButton.textContent = "Open release page";
    downloadButton.setAttribute("aria-disabled", "false");
    extraDownloads.replaceChildren();
    installNote.textContent = "You can browse all published assets on GitHub Releases.";
    downloadStatus.textContent = message;
    downloadResult.setAttribute("aria-busy", "false");
  }

  function updateDownload() {
    const platform = platformSelect.value;
    const architecture = currentArchitecture();
    let asset;
    let additionalAssets = [];
    let note;
    let title;

    switch (platform) {
      case "windows":
        asset = matchingAsset(/^TriangulumSpeech-.*\.msix$/i);
        additionalAssets = [matchingAsset(/^TriangulumSpeech-.*-Dev\.cer$/i)].filter(Boolean);
        title = "Windows MSIX";
        note = "Windows 10 (version 2004+) or Windows 11, x86_64. A development certificate may be needed to install an unsigned or development-signed package. Only trust certificates you understand.";
        break;
      case "debian":
        asset = matchingAsset(new RegExp(`^triangulum-speech_.*_${architecture === "x64" ? "amd64" : "arm64"}\\.deb$`, "i"));
        title = `Debian / Ubuntu · ${architecture === "x64" ? "x86_64" : "ARM64"}`;
        note = "Install with: sudo apt install ./<downloaded-package>.deb\nRun /opt/triangulum-speech/setup-backend.sh to set up text extraction and online voices.";
        break;
      case "arch":
        asset = matchingAsset(/^triangulum-speech-.*-x86_64\.pkg\.tar\.zst$/i);
        title = "Arch Linux · x86_64";
        note = "Install with: sudo pacman -U ./<downloaded-package>.pkg.tar.zst. Linux speech synthesis uses online Edge TTS.";
        break;
      case "appimage":
        asset = matchingAsset(new RegExp(`^TriangulumSpeech-.*-${architecture === "x64" ? "x86_64" : "aarch64"}\\.AppImage$`, "i"));
        title = `Linux AppImage · ${architecture === "x64" ? "x86_64" : "ARM64"}`;
        note = "Make the downloaded file executable, then run it. Linux speech synthesis uses online Edge TTS.";
        break;
      case "flatpak":
        asset = matchingAsset(/^TriangulumSpeech\.flatpak$/i);
        title = "Linux Flatpak · x86_64";
        note = "Install with: flatpak install --user ./TriangulumSpeech.flatpak. Linux speech synthesis uses online Edge TTS.";
        break;
      default:
        setUnavailable("Choose a supported platform to find its release asset.");
        return;
    }

    extraDownloads.replaceChildren();
    if (platform === "windows" && additionalAssets.length) {
      extraDownloads.append(assetLink(additionalAssets[0], `Development certificate · ${additionalAssets[0].name}`));
    }

    assetTitle.textContent = title;
    installNote.textContent = note;
    if (!asset) {
      assetDetails.textContent = "This package is not present in the latest release.";
      downloadButton.href = fallbackReleaseUrl;
      downloadButton.textContent = "Browse release assets";
      downloadButton.removeAttribute("aria-disabled");
      downloadStatus.textContent = "The latest release is missing this package. Please check the release page.";
      downloadResult.setAttribute("aria-busy", "false");
      return;
    }

    assetDetails.textContent = `${asset.name} · ${formatBytes(asset.size)}`;
    downloadButton.href = asset.browser_download_url;
    downloadButton.setAttribute("download", asset.name);
    downloadButton.textContent = "Download";
    downloadButton.removeAttribute("aria-disabled");
    downloadStatus.textContent = "Official asset from GitHub Releases. Check the file name and architecture before installing.";
    downloadResult.setAttribute("aria-busy", "false");
  }

  function formatBytes(bytes) {
    if (!Number.isFinite(bytes) || bytes <= 0) return "Release asset";
    return `${(bytes / 1024 / 1024).toFixed(1)} MB`;
  }

  function updateArchitectureOptions() {
    const selectedPlatform = platformOptions[platformSelect.value];
    if (!selectedPlatform) {
      architectureField.hidden = true;
      if (release) updateDownload();
      return;
    }
    const supported = selectedPlatform.architectures;
    const previous = architectureSelect.value;
    architectureSelect.replaceChildren(...supported.map((architecture) => {
      const option = document.createElement("option");
      option.value = architecture;
      option.textContent = architecture === "x64" ? "x86_64" : "ARM64";
      return option;
    }));
    architectureField.hidden = supported.length < 2;
    architectureSelect.value = supported.includes(previous) ? previous : supported[0];
    if (release) updateDownload();
  }

  function detectPlatform() {
    const platform = `${navigator.userAgentData?.platform || navigator.platform || ""} ${navigator.userAgent || ""}`.toLowerCase();
    if (platform.includes("win")) return "windows";
    if (platform.includes("linux")) return "debian";
    return "";
  }

  platformSelect.value = detectPlatform();
  const architecture = `${navigator.userAgentData?.architecture || ""} ${navigator.platform || ""} ${navigator.userAgent || ""}`.toLowerCase();
  if (platformSelect.value === "debian" && /arm|aarch64/.test(architecture)) {
    architectureSelect.value = "arm64";
  }
  platformSelect.addEventListener("change", updateArchitectureOptions);
  architectureSelect.addEventListener("change", updateDownload);
  updateArchitectureOptions();

  fetch(latestReleaseUrl, { headers: { Accept: "application/vnd.github+json" } })
    .then((response) => {
      if (!response.ok) throw new Error(`GitHub returned ${response.status}`);
      return response.json();
    })
    .then((data) => {
      if (!Array.isArray(data.assets)) throw new Error("Release assets were not available");
      release = data;
      releaseName.textContent = `${data.name || data.tag_name} · Latest`;
      downloadStatus.textContent = data.published_at
        ? `Published ${new Date(data.published_at).toLocaleDateString()}. Official asset from GitHub Releases.`
        : "Official assets from GitHub Releases.";
      updateDownload();
    })
    .catch(() => {
      releaseName.textContent = "Latest release";
      setUnavailable("Could not retrieve the latest release details right now.");
    });
})();

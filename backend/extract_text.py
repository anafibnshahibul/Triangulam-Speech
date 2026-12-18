#!/usr/bin/env python3
"""Local text extraction endpoint for Triangulum Speech. Writes one JSON object to stdout."""
from __future__ import annotations

import json
import os
import shutil
import sys
from pathlib import Path
from typing import Any

TEXT_EXTENSIONS = {".txt", ".md", ".log", ".csv"}
IMAGE_EXTENSIONS = {".jpg", ".jpeg", ".png", ".bmp", ".webp", ".tif", ".tiff"}
SUPPORTED = TEXT_EXTENSIONS | {".pdf", ".docx"} | IMAGE_EXTENSIONS
MAX_SOURCE_BYTES = 100 * 1024 * 1024
MAX_OCR_DIMENSION = 3600


def _ensure_utf8_stdout() -> None:
    if hasattr(sys.stdout, "reconfigure"):
        try:
            sys.stdout.reconfigure(encoding="utf-8", errors="replace")
        except Exception:
            pass


def _resolve_tesseract_and_lang() -> tuple[Any, Any, str, str]:
    try:
        from PIL import Image, ImageOps, ImageSequence, ImageStat  # noqa: F401
        import pytesseract
    except ImportError as exc:
        raise RuntimeError(
            "Pillow or pytesseract is missing. Run scripts\\Setup-OfflineBackend.ps1."
        ) from exc

    configured = os.environ.get("TRIANGULUM_TESSERACT_EXE", "").strip()
    tess_path: Path | None = None
    if configured:
        candidate = Path(configured)
        if not candidate.is_file():
            raise RuntimeError(
                f"Tesseract OCR executable was not found: {configured}. Run scripts\\Setup-OfflineBackend.ps1."
            )
        tess_path = candidate
    else:
        script_root = Path(__file__).resolve().parent.parent
        candidates = [
            script_root / "Tesseract-OCR" / "tesseract.exe",
            Path(r"D:\TriangulumSpeech\Tesseract-OCR\tesseract.exe"),
            Path(r"C:\Program Files\Tesseract-OCR\tesseract.exe"),
            Path(r"C:\Program Files (x86)\Tesseract-OCR\tesseract.exe"),
        ]
        for candidate in candidates:
            if candidate.is_file():
                tess_path = candidate
                break
        if tess_path is None:
            which_tess = shutil.which("tesseract")
            if which_tess:
                tess_path = Path(which_tess)

    if tess_path is None or not tess_path.is_file():
        raise RuntimeError(
            "Tesseract OCR is not installed. Run scripts\\Setup-OfflineBackend.ps1."
        )

    pytesseract.pytesseract.tesseract_cmd = str(tess_path)

    tessdata_env = os.environ.get("TESSDATA_PREFIX", "").strip()
    tessdata_dir: Path | None = None
    if tessdata_env and Path(tessdata_env).is_dir():
        tessdata_dir = Path(tessdata_env)
    elif (tess_path.parent / "tessdata").is_dir():
        tessdata_dir = tess_path.parent / "tessdata"
        os.environ["TESSDATA_PREFIX"] = str(tessdata_dir)
    elif Path(r"D:\TriangulumSpeech\Tesseract-OCR\tessdata").is_dir():
        tessdata_dir = Path(r"D:\TriangulumSpeech\Tesseract-OCR\tessdata")
        os.environ["TESSDATA_PREFIX"] = str(tessdata_dir)

    tess_config = ""
    language = (os.environ.get("TRIANGULUM_OCR_LANG", "eng") or "eng").strip()

    try:
        installed_languages = set(pytesseract.get_languages(config=tess_config))
    except pytesseract.TesseractNotFoundError as exc:
        raise RuntimeError(
            "Tesseract OCR is not installed. Run scripts\\Setup-OfflineBackend.ps1."
        ) from exc
    except Exception as exc:
        raise RuntimeError(f"Could not query Tesseract OCR languages: {exc}") from exc

    requested_languages = {part.strip() for part in language.split("+") if part.strip()}
    if not requested_languages:
        requested_languages = {"eng"}
        language = "eng"
    missing_languages = requested_languages - installed_languages
    if missing_languages:
        missing = ", ".join(sorted(missing_languages))
        raise RuntimeError(
            f"Missing local OCR language data: {missing}. Run scripts\\Setup-OfflineBackend.ps1 -Languages {missing}."
        )

    return pytesseract, (Image, ImageOps, ImageSequence, ImageStat), language, tess_config


def _prepare_image_for_ocr(image: Any, pil_modules: tuple[Any, Any, Any, Any]) -> Any:
    Image, ImageOps, _, ImageStat = pil_modules

    image = ImageOps.exif_transpose(image)

    has_alpha = image.mode in ("RGBA", "LA", "PA") or (
        image.mode == "P" and "transparency" in image.info
    )
    if has_alpha:
        rgba = image.convert("RGBA")
        background = Image.new("RGBA", rgba.size, (255, 255, 255, 255))
        image = Image.alpha_composite(background, rgba).convert("RGB")
    elif image.mode != "RGB":
        image = image.convert("RGB")

    # Invert dark-background screenshots (light text on dark background) for Tesseract LSTM.
    gray = image.convert("L")
    median_luma = ImageStat.Stat(gray).median[0]
    if median_luma < 90:
        image = ImageOps.invert(image)

    width, height = image.size
    if width > 0 and height > 0 and max(width, height) < 1400 and min(width, height) < 900:
        scale = 3 if max(width, height) < 400 else 2
        new_w = min(width * scale, MAX_OCR_DIMENSION)
        new_h = min(height * scale, MAX_OCR_DIMENSION)
        if new_w > width or new_h > height:
            image = image.resize((new_w, new_h), Image.Resampling.LANCZOS)

    # Small white margin prevents edge-touching glyphs from being clipped by Tesseract.
    return ImageOps.expand(image, border=16, fill=(255, 255, 255))


def _ocr_pil_image(
    image: Any,
    ocr_context: tuple[Any, Any, str, str],
) -> str:
    pytesseract, pil_modules, language, tess_config = ocr_context
    prepared = _prepare_image_for_ocr(image, pil_modules)
    return pytesseract.image_to_string(prepared, lang=language, config=tess_config).strip()


def _extract_pdf(path: Path) -> str:
    try:
        import pymupdf
    except ImportError as exc:
        raise RuntimeError("PyMuPDF is missing. Run scripts\\Setup-OfflineBackend.ps1.") from exc

    ocr_context: tuple[Any, Any, str, str] | None = None
    page_texts: list[str] = []

    with pymupdf.open(path) as document:
        if document.needs_pass:
            raise ValueError("This PDF is password-protected. Unlock it before extracting text.")
        if document.page_count == 0:
            raise ValueError("This PDF contains no pages.")

        for page in document:
            embedded = page.get_text("text").strip()
            compact_len = len("".join(embedded.split()))
            has_images = bool(page.get_images(full=False))
            needs_ocr = compact_len == 0 or (compact_len < 20 and has_images)

            if not needs_ocr:
                page_texts.append(embedded)
                continue

            if ocr_context is None:
                ocr_context = _resolve_tesseract_and_lang()

            Image = ocr_context[1][0]
            rect = page.rect
            max_pt = max(rect.width, rect.height, 1.0)
            target_scale = 250.0 / 72.0
            max_allowed_scale = MAX_OCR_DIMENSION / max_pt
            scale = max(1.0, min(target_scale, max_allowed_scale))
            pixmap = page.get_pixmap(matrix=pymupdf.Matrix(scale, scale), alpha=False)
            page_image = Image.frombytes("RGB", (pixmap.width, pixmap.height), pixmap.samples)
            ocr_text = _ocr_pil_image(page_image, ocr_context)

            if ocr_text and len("".join(ocr_text.split())) > compact_len:
                page_texts.append(ocr_text)
            elif embedded:
                page_texts.append(embedded)

    return "\n\n".join(text for text in page_texts if text).strip()


def _extract_docx_table(table_element: Any, doc: Any) -> list[str]:
    from docx.table import Table

    table = Table(table_element, doc)
    lines: list[str] = []
    for row in table.rows:
        seen_cells: set[int] = set()
        cells: list[str] = []
        for cell in row.cells:
            cell_id = id(cell._tc)
            if cell_id in seen_cells:
                continue
            seen_cells.add(cell_id)
            cell_text = " ".join(p.text.strip() for p in cell.paragraphs if p.text.strip())
            if cell_text:
                cells.append(cell_text)
            for nested in cell.tables:
                lines.extend(_extract_docx_table(nested._tbl, doc))
        if cells:
            lines.append("\t".join(cells))
    return lines


def _extract_docx(path: Path) -> str:
    try:
        from docx import Document
        from docx.text.paragraph import Paragraph
    except ImportError as exc:
        raise RuntimeError("python-docx is missing. Run scripts\\Setup-OfflineBackend.ps1.") from exc

    document = Document(path)
    blocks: list[str] = []

    body = document.element.body
    if body is not None:
        for child in body:
            tag = child.tag
            if tag.endswith("}p"):
                text = Paragraph(child, document).text.strip()
                if text:
                    blocks.append(text)
            elif tag.endswith("}tbl"):
                blocks.extend(_extract_docx_table(child, document))

    if not blocks:
        for paragraph in document.paragraphs:
            if paragraph.text.strip():
                blocks.append(paragraph.text.strip())
        for table in document.tables:
            blocks.extend(_extract_docx_table(table._tbl, document))

    return "\n".join(blocks).strip()


def _extract_image(path: Path) -> str:
    ocr_context = _resolve_tesseract_and_lang()
    Image, _, ImageSequence, _ = ocr_context[1]
    frame_texts: list[str] = []
    with Image.open(path) as image:
        for frame in ImageSequence.Iterator(image):
            text = _ocr_pil_image(frame, ocr_context)
            if text:
                frame_texts.append(text)
    return "\n\n".join(frame_texts).strip()


def extract(path_text: str) -> str:
    path = Path(path_text).expanduser().resolve(strict=True)
    if not path.is_file():
        raise ValueError("The selected path is not a file.")
    extension = path.suffix.lower()
    if extension == ".doc":
        raise ValueError("Legacy .doc files are not supported directly. Save the document as .docx or .pdf.")
    if extension not in SUPPORTED:
        raise ValueError("Choose a TXT, MD, LOG, CSV, PDF, DOCX, JPG, PNG, BMP, WEBP, or TIFF file.")
    if path.stat().st_size > MAX_SOURCE_BYTES:
        raise ValueError("Files larger than 100 MB are not supported.")

    if extension in TEXT_EXTENSIONS:
        return path.read_text(encoding="utf-8-sig", errors="replace").strip()
    if extension == ".pdf":
        return _extract_pdf(path)
    if extension == ".docx":
        return _extract_docx(path)
    return _extract_image(path)


def main() -> int:
    _ensure_utf8_stdout()
    try:
        if len(sys.argv) != 2:
            raise ValueError("Expected exactly one file path.")
        text = extract(sys.argv[1])
        if not text:
            suffix = Path(sys.argv[1]).suffix.lower()
            if suffix == ".pdf":
                raise ValueError(
                    "No readable text was found in this PDF. Check the OCR language or PDF quality."
                )
            if suffix in IMAGE_EXTENSIONS:
                raise ValueError(
                    "OCR found no readable text. Check the image clarity or selected Tesseract OCR language."
                )
            raise ValueError("The selected file contains no readable text.")
        print(json.dumps({"text": text}, ensure_ascii=False))
        return 0
    except Exception as exc:  # output is intentionally structured for the C# host
        print(json.dumps({"error": str(exc)}, ensure_ascii=False))
        return 2


if __name__ == "__main__":
    raise SystemExit(main())

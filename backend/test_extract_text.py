"""Local integration tests for supported text extraction paths (no network/API)."""
import io
import os
import tempfile
import unittest
from pathlib import Path

import pymupdf
from docx import Document
from PIL import Image, ImageDraw, ImageFont

from extract_text import extract


def _load_font(size: int = 64):
    font_path = Path(r"C:\Windows\Fonts\arial.ttf")
    if font_path.exists():
        return ImageFont.truetype(str(font_path), size)
    return ImageFont.load_default(size=size)


class ExtractTextTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        tess = Path(r"D:\TriangulumSpeech\Tesseract-OCR")
        if (tess / "tesseract.exe").is_file():
            os.environ["TRIANGULUM_TESSERACT_EXE"] = str(tess / "tesseract.exe")
            os.environ["TESSDATA_PREFIX"] = str(tess / "tessdata")
        os.environ["TRIANGULUM_OCR_LANG"] = "eng"

    def tearDown(self):
        self.temp.cleanup()

    def _require_tesseract(self) -> None:
        tess = Path(os.environ.get("TRIANGULUM_TESSERACT_EXE", r"D:\TriangulumSpeech\Tesseract-OCR\tesseract.exe"))
        if not tess.is_file():
            self.skipTest("Tesseract is not installed")

    def test_txt(self):
        path = self.root / "sample.txt"
        path.write_text("Offline hello", encoding="utf-8")
        self.assertEqual(extract(str(path)), "Offline hello")

    def test_pdf_searchable(self):
        path = self.root / "sample.pdf"
        with pymupdf.open() as pdf:
            page = pdf.new_page()
            page.insert_text((72, 72), "Local PDF text")
            pdf.save(path)
        self.assertIn("Local PDF text", extract(str(path)))

    def test_pdf_scanned_image_only_uses_ocr(self):
        self._require_tesseract()
        img = Image.new("RGB", (900, 220), "white")
        draw = ImageDraw.Draw(img)
        draw.text((24, 55), "SCANNED PDF OCR", fill="black", font=_load_font(68))
        buf = io.BytesIO()
        img.save(buf, format="PNG")

        path = self.root / "scanned.pdf"
        with pymupdf.open() as pdf:
            page = pdf.new_page(width=900, height=220)
            page.insert_image(page.rect, stream=buf.getvalue())
            pdf.save(path)

        content = extract(str(path)).upper()
        self.assertIn("SCANNED PDF OCR", content)

    def test_pdf_hybrid_text_and_scanned_page(self):
        self._require_tesseract()
        img = Image.new("RGB", (900, 220), "white")
        draw = ImageDraw.Draw(img)
        draw.text((24, 55), "PAGE TWO IMAGE", fill="black", font=_load_font(68))
        buf = io.BytesIO()
        img.save(buf, format="PNG")

        path = self.root / "hybrid.pdf"
        with pymupdf.open() as pdf:
            p1 = pdf.new_page()
            p1.insert_text((72, 72), "Page one embedded text")
            p2 = pdf.new_page(width=900, height=220)
            p2.insert_image(p2.rect, stream=buf.getvalue())
            pdf.save(path)

        content = extract(str(path))
        self.assertIn("Page one embedded text", content)
        self.assertIn("PAGE TWO IMAGE", content.upper())

    def test_docx_includes_paragraph_table_and_preserves_order(self):
        path = self.root / "sample.docx"
        doc = Document()
        doc.add_paragraph("First paragraph")
        table = doc.add_table(rows=1, cols=2)
        table.cell(0, 0).text = "Left cell"
        table.cell(0, 1).text = "Right cell"
        doc.add_paragraph("Last paragraph")
        doc.save(path)
        content = extract(str(path))
        self.assertIn("First paragraph", content)
        self.assertIn("Left cell\tRight cell", content)
        self.assertIn("Last paragraph", content)
        self.assertLess(content.index("First paragraph"), content.index("Left cell"))
        self.assertLess(content.index("Left cell"), content.index("Last paragraph"))

    def test_ocr_english(self):
        self._require_tesseract()
        image = Image.new("RGB", (900, 220), "white")
        draw = ImageDraw.Draw(image)
        draw.text((24, 55), "OFFLINE OCR", fill="black", font=_load_font(72))
        path = self.root / "ocr.png"
        image.save(path)
        self.assertIn("OFFLINE OCR", extract(str(path)).upper())

    def test_ocr_transparent_png(self):
        self._require_tesseract()
        image = Image.new("RGBA", (900, 220), (0, 0, 0, 0))
        draw = ImageDraw.Draw(image)
        draw.text((24, 55), "ALPHA TEXT", fill=(0, 0, 0, 255), font=_load_font(72))
        path = self.root / "transparent.png"
        image.save(path)
        self.assertIn("ALPHA TEXT", extract(str(path)).upper())

    def test_ocr_dark_background_screenshot(self):
        self._require_tesseract()
        image = Image.new("RGB", (900, 220), (17, 24, 39))
        draw = ImageDraw.Draw(image)
        draw.text((24, 55), "DARK MODE", fill=(242, 245, 251), font=_load_font(72))
        path = self.root / "dark.png"
        image.save(path)
        self.assertIn("DARK MODE", extract(str(path)).upper())

    def test_ocr_exif_rotated_jpeg(self):
        self._require_tesseract()
        image = Image.new("RGB", (900, 220), "white")
        draw = ImageDraw.Draw(image)
        draw.text((24, 55), "EXIF UPRIGHT", fill="black", font=_load_font(68))
        rotated = image.rotate(90, expand=True)
        exif = rotated.getexif()
        exif[274] = 6  # Rotate 90 CW to restore upright orientation
        path = self.root / "rotated.jpg"
        rotated.save(path, exif=exif, quality=95)
        self.assertIn("EXIF UPRIGHT", extract(str(path)).upper())

    def test_ocr_webp(self):
        self._require_tesseract()
        image = Image.new("RGB", (900, 220), "white")
        draw = ImageDraw.Draw(image)
        draw.text((24, 55), "WEBP OCR", fill="black", font=_load_font(72))
        path = self.root / "sample.webp"
        image.save(path, format="WEBP")
        self.assertIn("WEBP OCR", extract(str(path)).upper())

    def test_ocr_multipage_tiff(self):
        self._require_tesseract()
        frames = []
        for label in ("TIFF ONE", "TIFF TWO"):
            img = Image.new("RGB", (900, 220), "white")
            ImageDraw.Draw(img).text((24, 55), label, fill="black", font=_load_font(68))
            frames.append(img)
        path = self.root / "multipage.tiff"
        frames[0].save(path, save_all=True, append_images=frames[1:])
        content = extract(str(path)).upper()
        self.assertIn("TIFF ONE", content)
        self.assertIn("TIFF TWO", content)

    def test_ocr_small_image_upscaling(self):
        self._require_tesseract()
        image = Image.new("RGB", (260, 70), "white")
        ImageDraw.Draw(image).text((12, 16), "SMALL", fill="black", font=_load_font(34))
        path = self.root / "small.png"
        image.save(path)
        self.assertIn("SMALL", extract(str(path)).upper())

    def test_pdf_encrypted_rejected(self):
        path = self.root / "locked.pdf"
        with pymupdf.open() as pdf:
            page = pdf.new_page()
            page.insert_text((72, 72), "Secret")
            pdf.save(path, encryption=pymupdf.PDF_ENCRYPT_AES_256, owner_pw="owner", user_pw="user")
        with self.assertRaisesRegex(ValueError, "password-protected"):
            extract(str(path))

    def test_unsupported_file_is_rejected(self):
        path = self.root / "sample.bin"
        path.write_bytes(b"not supported")
        with self.assertRaisesRegex(ValueError, "Choose a TXT"):
            extract(str(path))

    def test_legacy_doc_has_helpful_error(self):
        path = self.root / "old.doc"
        path.write_bytes(b"fake doc")
        with self.assertRaisesRegex(ValueError, "Legacy .doc"):
            extract(str(path))


if __name__ == "__main__":
    unittest.main()

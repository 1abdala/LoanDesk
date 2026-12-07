"""
Generates the fictional test files used by docs/uat-test-cases.md.

Run from the repository root:   python docs/uat-files/generate_uat_files.py

Every PDF is a valid one-page PDF that says it is a fictional LoanDesk test
document. The large files are padded with a filler stream to reach an exact size
(the filler compresses to almost nothing in git).
"""
import zipfile
from pathlib import Path

OUT = Path(__file__).parent
MB = 1024 * 1024


def make_pdf(title: str, target_size: int | None = None) -> bytes:
    """Build a minimal valid PDF; if target_size is given, pad to exactly that many bytes."""

    def build(padding: int) -> bytes:
        text = f"BT /F1 18 Tf 72 720 Td (FICTIONAL TEST DOCUMENT - {title}) Tj ET\n" \
               "BT /F1 12 Tf 72 690 Td (LoanDesk UAT - contains no real company or personal data.) Tj ET"
        objects = [
            b"<< /Type /Catalog /Pages 2 0 R >>",
            b"<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            b"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] "
            b"/Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            f"<< /Length {len(text)} >>\nstream\n{text}\nendstream".encode(),
            b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            # Object 6 is not referenced by any page: it only adds bytes.
            f"<< /Length {padding} >>\nstream\n".encode() + b"0" * padding + b"\nendstream",
        ]
        out = bytearray(b"%PDF-1.4\n")
        offsets = []
        for number, body in enumerate(objects, start=1):
            offsets.append(len(out))
            out += f"{number} 0 obj\n".encode() + body + b"\nendobj\n"
        xref_at = len(out)
        out += f"xref\n0 {len(objects) + 1}\n0000000000 65535 f \n".encode()
        out += b"".join(f"{o:010d} 00000 n \n".encode() for o in offsets)
        out += f"trailer\n<< /Size {len(objects) + 1} /Root 1 0 R >>\nstartxref\n{xref_at}\n%%EOF\n".encode()
        return bytes(out)

    if target_size is None:
        return build(0)
    padding = target_size - len(build(0))
    for _ in range(5):  # the startxref number can gain a digit; adjust until exact
        pdf = build(padding)
        if len(pdf) == target_size:
            return pdf
        padding += target_size - len(pdf)
    raise RuntimeError("could not reach target size")


def make_docx(text: str) -> bytes:
    """A minimal Word document (a ZIP file starting with 'PK', not '%PDF-')."""
    path = OUT / "_tmp.docx"
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("[Content_Types].xml",
                   '<?xml version="1.0" encoding="UTF-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
                   '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
                   '<Default Extension="xml" ContentType="application/xml"/>'
                   '<Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>'
                   '</Types>')
        z.writestr("_rels/.rels",
                   '<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
                   '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>'
                   '</Relationships>')
        z.writestr("word/document.xml",
                   '<?xml version="1.0" encoding="UTF-8"?><w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">'
                   f'<w:body><w:p><w:r><w:t>{text}</w:t></w:r></w:p></w:body></w:document>')
    data = path.read_bytes()
    path.unlink()
    return data


FILES = {
    "financial-statement.pdf": make_pdf("Financial statement", 1 * MB),
    "ssm-certificate.pdf": make_pdf("SSM certificate", 200 * 1024),
    "exactly-5mb.pdf": make_pdf("Exactly 5 MB", 5 * MB),          # 5,242,880 bytes: must be accepted
    "too-large.pdf": make_pdf("Too large", 6_000_000),            # over 5 MB: must be rejected
    "not-really-a-pdf.pdf": make_docx("FICTIONAL TEST DOCUMENT - Word file renamed to .pdf"),
    "letter.docx": make_docx("FICTIONAL TEST DOCUMENT - Word letter"),
}

if __name__ == "__main__":
    for name, data in FILES.items():
        (OUT / name).write_bytes(data)
        print(f"{name:26} {len(data):>10,} bytes  starts with {data[:5]!r}")

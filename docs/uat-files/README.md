# UAT test files

Fictional files for the upload tests in `../uat-test-cases.md` (UAT-08 to UAT-10). They contain no real company or personal data.

| File | Size | Expected result when uploaded |
|------|------|-------------------------------|
| `financial-statement.pdf` | 1 MB | Accepted |
| `ssm-certificate.pdf` | 200 KB | Accepted |
| `exactly-5mb.pdf` | 5,242,880 bytes (exactly 5 MB) | Accepted – upper limit is inclusive |
| `too-large.pdf` | 6,000,000 bytes | Rejected: "Maximum file size is 5 MB." |
| `not-really-a-pdf.pdf` | small | Rejected: "Only PDF files are allowed." – a Word file renamed to `.pdf`; caught by the content check |
| `letter.docx` | small | Rejected: "Only PDF files are allowed." – caught by the extension check |

To recreate the files, run this from the repository root:

```
python docs/uat-files/generate_uat_files.py
```

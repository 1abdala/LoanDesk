import { useRef, useState, type ChangeEvent } from 'react'
import { applicantApi } from '../../api/applicant'
import { ApiError } from '../../api/client'
import type { LoanApplication } from '../../api/types'
import { ErrorList } from '../../components/ErrorList'
import { saveBlob } from '../../utils/download'
import { formatDateTimeMyt, formatFileSize } from '../../utils/format'

interface Props {
  application: LoanApplication
  onChanged: () => void
}

/**
 * US-03: supporting documents. The file rules (PDF only, 5 MB, 5 files) are checked by the
 * API, which also looks at the file content, so its messages are shown as they are.
 */
export function DocumentsSection({ application, onChanged }: Props) {
  const fileInput = useRef<HTMLInputElement>(null)
  const [error, setError] = useState<ApiError | null>(null)
  const [busy, setBusy] = useState<string | null>(null)

  const run = async (label: string, action: () => Promise<unknown>) => {
    setBusy(label)
    setError(null)
    try {
      await action()
      onChanged()
    } catch (e) {
      setError(e instanceof ApiError ? e : new ApiError(0, 'Could not reach the server. Please try again.'))
    } finally {
      setBusy(null)
    }
  }

  const handleFileChosen = async (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0]
    event.target.value = '' // allow choosing the same file again
    if (file) await run(`Uploading ${file.name}…`, () => applicantApi.uploadDocument(application.id, file))
  }

  const handleDownload = async (documentId: string) => {
    try {
      const { blob, fileName } = await applicantApi.downloadDocument(application.id, documentId)
      saveBlob(blob, fileName)
    } catch (e) {
      setError(e instanceof ApiError ? e : new ApiError(0, 'Could not download the file.'))
    }
  }

  return (
    <section className="card">
      <h2>Supporting documents</h2>
      <ErrorList error={error} />
      {application.documents.length === 0 ? (
        <p className="muted">No documents uploaded yet. At least one is needed to submit.</p>
      ) : (
        <table>
          <thead><tr><th>File</th><th className="number">Size</th><th>Uploaded</th><th /></tr></thead>
          <tbody>
            {application.documents.map((d) => (
              <tr key={d.id}>
                <td>{d.fileName}</td>
                <td className="number">{formatFileSize(d.sizeBytes)}</td>
                <td>{formatDateTimeMyt(d.uploadedAtUtc)}</td>
                <td className="row-actions">
                  <button type="button" className="link" onClick={() => handleDownload(d.id)}>Download</button>
                  {application.canEdit && (
                    <button type="button" className="link danger" disabled={busy !== null}
                      aria-label={`Delete ${d.fileName}`}
                      onClick={() => run('Deleting…', () => applicantApi.deleteDocument(application.id, d.id))}>
                      Delete
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {application.canEdit && (
        <div className="upload">
          <label htmlFor="upload" className="button secondary">Upload PDF</label>
          <input id="upload" ref={fileInput} type="file" accept=".pdf,application/pdf" className="visually-hidden"
            disabled={busy !== null} onChange={handleFileChosen} />
          <span className="hint">{busy ?? 'PDF only, at most 5 MB per file and 5 files.'}</span>
        </div>
      )}
    </section>
  )
}

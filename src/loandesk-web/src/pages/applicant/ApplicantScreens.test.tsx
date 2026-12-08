import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it } from 'vitest'
import type { ApplicantTimelineEntry } from '../../api/types'
import { APP_ID, application, createdOnly } from '../../test/data'
import { fakeApi, jsonResponse, renderApp, storeSession } from '../../test/helpers'

const base = '/api/my/applications'

beforeEach(() => {
  storeSession(['Applicant'], 'aminah@kedaimaju.demo')
})

describe('My applications (US-05)', () => {
  it('shows an empty page for a new applicant (UAT-01)', async () => {
    fakeApi({ [`GET ${base}`]: () => jsonResponse(200, []) })

    renderApp('/my/applications')

    expect(await screen.findByText(/You have no applications yet/)).toBeInTheDocument()
  })

  it('lists company, amount in ringgit, status and last update in MYT (UAT-18)', async () => {
    fakeApi({ [`GET ${base}`]: () => jsonResponse(200, [
      { id: APP_ID, companyName: 'Kedai Maju Sdn Bhd', requestedAmount: 180000, status: 'PendingApproval', lastUpdatedAtUtc: '2026-12-07T03:15:00Z' },
    ]) })

    renderApp('/my/applications')

    const row = (await screen.findByRole('link', { name: 'Kedai Maju Sdn Bhd' })).closest('tr')!
    expect(row).toHaveTextContent('RM 180,000.00')
    expect(row).toHaveTextContent('Pending Approval')
    expect(row).toHaveTextContent('7 Dec 2026, 11:15 MYT')
  })
})

describe('Draft (US-02)', () => {
  it('saves a new draft and opens it (UAT-05)', async () => {
    const api = fakeApi({
      [`POST ${base}`]: () => jsonResponse(201, application({ documents: [] })),
      [`GET ${base}/${APP_ID}`]: () => jsonResponse(200, application({ documents: [] })),
      [`GET ${base}/${APP_ID}/timeline`]: () => jsonResponse(200, createdOnly),
    })
    renderApp('/my/applications/new')

    await userEvent.type(screen.getByLabelText('Company name'), 'Kedai Maju Sdn Bhd')
    await userEvent.type(screen.getByLabelText('Requested amount (RM)'), '150000')
    await userEvent.click(screen.getByRole('button', { name: 'Save draft' }))

    expect(await screen.findByText('Draft saved. You can now upload documents.')).toBeInTheDocument()
    expect(screen.getByText(APP_ID)).toBeInTheDocument() // the application number to write down
    const body = JSON.parse(String(api.mock.calls[0][1]?.body))
    expect(body).toMatchObject({ companyName: 'Kedai Maju Sdn Bhd', requestedAmount: 150000, tenureMonths: null })
  })

  it('shows a format error next to the amount field (UAT-07)', async () => {
    fakeApi({
      [`GET ${base}/${APP_ID}`]: () => jsonResponse(200, application()),
      [`GET ${base}/${APP_ID}/timeline`]: () => jsonResponse(200, createdOnly),
      [`PUT ${base}/${APP_ID}`]: () => jsonResponse(400, {
        title: 'One or more validation errors occurred.',
        errors: { RequestedAmount: ['Requested amount must be greater than zero.'] },
      }),
    })
    renderApp(`/my/applications/${APP_ID}`)

    const amount = await screen.findByLabelText('Requested amount (RM)')
    await userEvent.clear(amount)
    await userEvent.type(amount, '-500')
    await userEvent.click(screen.getByRole('button', { name: 'Save draft' }))

    expect(await screen.findByText('Requested amount must be greater than zero.')).toBeInTheDocument()
    expect(screen.getByLabelText('Requested amount (RM)')).toHaveAttribute('aria-invalid', 'true')
  })
})

describe('Submit (US-04)', () => {
  it('saves what is on screen, then submits (UAT-12)', async () => {
    const api = fakeApi({
      [`GET ${base}/${APP_ID}`]: () => jsonResponse(200, application()),
      [`GET ${base}/${APP_ID}/timeline`]: () => jsonResponse(200, createdOnly),
      [`PUT ${base}/${APP_ID}`]: () => jsonResponse(200, application({ requestedAmount: 19999.99 })),
      [`POST ${base}/${APP_ID}/submit`]: () => jsonResponse(400, {
        title: 'The application does not meet the requirements.',
        errors: { Application: ['Requested amount must be between RM 20,000 and RM 1,000,000.'] },
      }),
    })
    renderApp(`/my/applications/${APP_ID}`)

    const amount = await screen.findByLabelText('Requested amount (RM)')
    await userEvent.clear(amount)
    await userEvent.type(amount, '19999.99')
    await userEvent.click(screen.getByRole('button', { name: 'Submit' }))

    expect(await screen.findByText('Requested amount must be between RM 20,000 and RM 1,000,000.')).toBeInTheDocument()
    const calls = api.mock.calls.map(([url, init]) => `${init?.method ?? 'GET'} ${url}`)
    expect(calls.indexOf(`PUT ${base}/${APP_ID}`)).toBeLessThan(calls.indexOf(`POST ${base}/${APP_ID}/submit`))
    expect(JSON.parse(String(api.mock.calls.find(([, i]) => i?.method === 'PUT')![1]!.body)).requestedAmount).toBe(19999.99)
  })

  it('lists every reason a submission was refused together (UAT-15)', async () => {
    fakeApi({
      [`GET ${base}/${APP_ID}`]: () => jsonResponse(200, application()),
      [`GET ${base}/${APP_ID}/timeline`]: () => jsonResponse(200, createdOnly),
      [`PUT ${base}/${APP_ID}`]: () => jsonResponse(200, application()),
      [`POST ${base}/${APP_ID}/submit`]: () => jsonResponse(400, {
        title: 'The application does not meet the requirements.',
        errors: { Application: [
          'Requested amount must be between RM 20,000 and RM 1,000,000.',
          'Tenure must be between 6 and 60 months.',
          'Company must have been trading for at least 2 years.',
        ] },
      }),
    })
    renderApp(`/my/applications/${APP_ID}`)

    await userEvent.click(await screen.findByRole('button', { name: 'Submit' }))

    const alert = await screen.findByRole('alert')
    expect(within(alert).getAllByRole('listitem')).toHaveLength(3)
    expect(alert).toHaveTextContent('The application cannot be submitted yet')
  })

  it('a submitted application can no longer be edited (UAT-17)', async () => {
    fakeApi({
      [`GET ${base}/${APP_ID}`]: () => jsonResponse(200, application({ status: 'Submitted', canEdit: false, canSubmit: false })),
      [`GET ${base}/${APP_ID}/timeline`]: () => jsonResponse(200, createdOnly),
    })
    renderApp(`/my/applications/${APP_ID}`)

    expect(await screen.findByText('RM 180,000.00')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Save draft' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Submit' })).not.toBeInTheDocument()
    expect(screen.queryByText('Upload PDF')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Delete/ })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Download' })).toBeInTheDocument()
  })
})

describe('Documents (US-03)', () => {
  it('shows the API message when a file is refused (UAT-09)', async () => {
    fakeApi({
      [`GET ${base}/${APP_ID}`]: () => jsonResponse(200, application()),
      [`GET ${base}/${APP_ID}/timeline`]: () => jsonResponse(200, createdOnly),
      [`POST ${base}/${APP_ID}/documents`]: () => jsonResponse(400, {
        title: 'One or more validation errors occurred.', errors: { File: ['Only PDF files are allowed.'] },
      }),
    })
    renderApp(`/my/applications/${APP_ID}`)

    const input = await screen.findByLabelText('Upload PDF')
    await userEvent.upload(input, new File(['PK'], 'not-really-a-pdf.pdf', { type: 'application/pdf' }))

    expect(await screen.findByText('Only PDF files are allowed.')).toBeInTheDocument()
  })

  it('uploads as multipart form data and shows the new list (UAT-08)', async () => {
    let documents = application().documents
    const api = fakeApi({
      [`GET ${base}/${APP_ID}`]: () => jsonResponse(200, application({ documents })),
      [`GET ${base}/${APP_ID}/timeline`]: () => jsonResponse(200, createdOnly),
      [`POST ${base}/${APP_ID}/documents`]: () => {
        documents = [...documents, { id: 'doc-2', fileName: 'ssm-certificate.pdf', sizeBytes: 204800, uploadedAtUtc: '2026-12-07T03:00:00Z' }]
        return jsonResponse(201, documents[1])
      },
    })
    renderApp(`/my/applications/${APP_ID}`)

    await userEvent.upload(await screen.findByLabelText('Upload PDF'), new File(['%PDF-'], 'ssm-certificate.pdf', { type: 'application/pdf' }))

    expect(await screen.findByText('ssm-certificate.pdf')).toBeInTheDocument()
    expect(screen.getByText('200 KB')).toBeInTheDocument()
    const upload = api.mock.calls.find(([, init]) => init?.method === 'POST')![1]!
    expect(upload.body).toBeInstanceOf(FormData)
    expect((upload.headers as Record<string, string>)['Content-Type']).toBeUndefined() // the browser adds the boundary
  })

  it('deletes a document (UAT-10)', async () => {
    let documents = application().documents
    fakeApi({
      [`GET ${base}/${APP_ID}`]: () => jsonResponse(200, application({ documents })),
      [`GET ${base}/${APP_ID}/timeline`]: () => jsonResponse(200, createdOnly),
      [`DELETE ${base}/${APP_ID}/documents/doc-1`]: () => {
        documents = []
        return jsonResponse(204)
      },
    })
    renderApp(`/my/applications/${APP_ID}`)

    await userEvent.click(await screen.findByRole('button', { name: 'Delete financial-statement.pdf' }))

    expect(await screen.findByText(/No documents uploaded yet/)).toBeInTheDocument()
  })
})

describe('Information requested and outcome (US-05, US-06, A-16)', () => {
  const timeline: ApplicantTimelineEntry[] = [
    { action: 'RequestInfo', fromStatus: 'UnderReview', toStatus: 'InfoRequested', actor: 'Bank', message: 'Please upload your 2025 audited accounts.', occurredAtUtc: '2026-12-08T01:00:00Z' },
    { action: 'StartReview', fromStatus: 'Submitted', toStatus: 'UnderReview', actor: 'Bank', message: null, occurredAtUtc: '2026-12-07T06:00:00Z' },
    ...createdOnly,
  ]

  it('shows the officer\'s question prominently and resubmits with a reply (UAT-25)', async () => {
    const api = fakeApi({
      [`GET ${base}/${APP_ID}`]: () => jsonResponse(200, application({
        status: 'InfoRequested', messageFromBank: 'Please upload your 2025 audited accounts.',
      })),
      [`GET ${base}/${APP_ID}/timeline`]: () => jsonResponse(200, timeline),
      [`PUT ${base}/${APP_ID}`]: () => jsonResponse(200, application({ status: 'InfoRequested' })),
      [`POST ${base}/${APP_ID}/submit`]: () => jsonResponse(200, application({ status: 'Submitted', canEdit: false, canSubmit: false })),
    })
    renderApp(`/my/applications/${APP_ID}`)

    const banner = (await screen.findByText('Message from the bank')).closest('.notice')!
    expect(banner).toHaveTextContent('Please upload your 2025 audited accounts.')
    await userEvent.type(screen.getByLabelText('Your reply to the bank (optional)'), 'Audited accounts uploaded.')
    await userEvent.click(screen.getByRole('button', { name: 'Resubmit' }))

    expect(await screen.findByText('Application resubmitted.')).toBeInTheDocument()
    const submit = api.mock.calls.find(([url]) => String(url).endsWith('/submit'))![1]!
    expect(JSON.parse(String(submit.body))).toEqual({ comment: 'Audited accounts uploaded.' })
  })

  it('shows the standard message after a rejection (UAT-40)', async () => {
    fakeApi({
      [`GET ${base}/${APP_ID}`]: () => jsonResponse(200, application({
        status: 'Rejected', canEdit: false, canSubmit: false,
        messageFromBank: 'Your application was not approved. Please contact the bank for details.',
      })),
      [`GET ${base}/${APP_ID}/timeline`]: () => jsonResponse(200, createdOnly),
    })
    renderApp(`/my/applications/${APP_ID}`)

    expect(await screen.findByText('Your application was not approved. Please contact the bank for details.')).toBeInTheDocument()
  })

  it('shows the history newest first, with staff shown as "Bank" (US-05 #2)', async () => {
    fakeApi({
      [`GET ${base}/${APP_ID}`]: () => jsonResponse(200, application({ status: 'InfoRequested' })),
      [`GET ${base}/${APP_ID}/timeline`]: () => jsonResponse(200, timeline),
    })
    renderApp(`/my/applications/${APP_ID}`)

    const items = within(await screen.findByRole('list', { name: 'History' })).getAllByRole('listitem')
    expect(items[0]).toHaveTextContent('More information requested')
    expect(items[0]).toHaveTextContent('8 Dec 2026, 09:00 MYT · Bank')
    expect(items[2]).toHaveTextContent('Application created')
  })

  it('another applicant\'s application shows "Application not found" (UAT-19)', async () => {
    fakeApi({
      [`GET ${base}/${APP_ID}`]: () => jsonResponse(404, { title: 'Application not found.' }),
      [`GET ${base}/${APP_ID}/timeline`]: () => jsonResponse(404, { title: 'Application not found.' }),
    })
    renderApp(`/my/applications/${APP_ID}`)

    expect(await screen.findByRole('heading', { name: 'Application not found' })).toBeInTheDocument()
    expect(screen.queryByText('Kedai Maju Sdn Bhd')).not.toBeInTheDocument()
  })
})

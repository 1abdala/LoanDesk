import { afterEach, describe, expect, it, vi } from 'vitest'
import { jsonResponse, mockFetch } from '../test/helpers'
import { ApiError, apiRequest, fileNameFrom, setAccessToken, setUnauthorizedHandler } from './client'

afterEach(() => {
  setAccessToken(null)
  setUnauthorizedHandler(null)
})

describe('apiRequest', () => {
  it('sends the access token and JSON body', async () => {
    const fetch = mockFetch(() => jsonResponse(200, { ok: true }))
    setAccessToken('abc')

    await apiRequest('/api/things', { method: 'POST', body: { name: 'x' } })

    const [url, init] = fetch.mock.calls[0]
    const headers = init?.headers as Record<string, string>
    expect(url).toBe('/api/things')
    expect(headers.Authorization).toBe('Bearer abc')
    expect(headers['Content-Type']).toBe('application/json')
    expect(init?.body).toBe('{"name":"x"}')
  })

  it('turns a validation ProblemDetails into field errors', async () => {
    mockFetch(() => jsonResponse(400, {
      title: 'One or more validation errors occurred.',
      errors: { Email: ['This email is already registered.'] },
    }))

    const error = await apiRequest('/api/auth/register').catch((e: unknown) => e)

    expect(error).toBeInstanceOf(ApiError)
    expect((error as ApiError).status).toBe(400)
    expect((error as ApiError).errorsFor('email')).toEqual(['This email is already registered.'])
  })

  it('uses the ProblemDetails title as the message', async () => {
    mockFetch(() => jsonResponse(409, { title: 'The user who recommended an application cannot make the final decision.' }))

    await expect(apiRequest('/api/x')).rejects.toThrow('cannot make the final decision')
  })

  it('ends the session on 401 when a token was sent', async () => {
    mockFetch(() => jsonResponse(401))
    const unauthorized = vi.fn()
    setAccessToken('expired-token')
    setUnauthorizedHandler(unauthorized)

    await expect(apiRequest('/api/x')).rejects.toBeInstanceOf(ApiError)
    expect(unauthorized).toHaveBeenCalledOnce()
  })

  it('does not end a session on 401 without a token (a failed login is not an expiry)', async () => {
    mockFetch(() => jsonResponse(401, { title: 'Invalid email or password.' }))
    const unauthorized = vi.fn()
    setUnauthorizedHandler(unauthorized)

    await expect(apiRequest('/api/auth/login', { method: 'POST', body: {} })).rejects.toThrow('Invalid email or password.')
    expect(unauthorized).not.toHaveBeenCalled()
  })
})

describe('fileNameFrom', () => {
  it('reads the header the API sends for downloads', () => {
    // Copied from a real response of GET /api/my/applications/{id}/documents/{documentId}.
    expect(fileNameFrom("attachment; filename=financial-statement.pdf; filename*=UTF-8''financial-statement.pdf"))
      .toBe('financial-statement.pdf')
  })

  it('prefers the UTF-8 name for names with special characters', () => {
    expect(fileNameFrom("attachment; filename=\"Penyata _ 2025.pdf\"; filename*=UTF-8''Penyata%20%E2%80%93%202025.pdf"))
      .toBe('Penyata – 2025.pdf')
  })

  it('falls back to a safe default', () => {
    expect(fileNameFrom(null)).toBe('document.pdf')
  })
})

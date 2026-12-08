import { describe, expect, it } from 'vitest'
import { toDetails, toFormValues } from './formValues'

describe('draft form values', () => {
  it('sends empty fields as null, so an incomplete draft can be saved (US-02 #3)', () => {
    const details = toDetails({ ...toFormValues(null), companyName: '  Kedai Maju Sdn Bhd  ' })

    expect(details.companyName).toBe('Kedai Maju Sdn Bhd')
    expect(details.requestedAmount).toBeNull()
    expect(details.dateOfIncorporation).toBeNull()
  })

  it('sends numbers as typed, including invalid ones, so the API can reject them (UAT-07)', () => {
    const details = toDetails({ ...toFormValues(null), requestedAmount: '-500', tenureMonths: '36', annualRevenue: '19999.99' })

    expect(details.requestedAmount).toBe(-500)
    expect(details.tenureMonths).toBe(36)
    expect(details.annualRevenue).toBe(19999.99)
  })

  it('round-trips saved values back into the form', () => {
    const values = toFormValues({
      companyName: 'Kedai Maju Sdn Bhd', ssmRegistrationNumber: '202001012345', dateOfIncorporation: '2023-12-01',
      industry: 'Retail', annualRevenue: 850000, requestedAmount: 180000, purpose: 'Van', tenureMonths: 36,
    })

    expect(values.requestedAmount).toBe('180000')
    expect(values.dateOfIncorporation).toBe('2023-12-01')
  })
})

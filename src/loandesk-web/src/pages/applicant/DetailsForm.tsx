import type { ApiError } from '../../api/client'
import type { LoanDetails } from '../../api/types'
import { FormField } from '../../components/FormField'
import type { DetailsFormValues } from './formValues'

interface Props {
  values: DetailsFormValues
  onChange: (field: keyof LoanDetails, value: string) => void
  error: ApiError | null
}

/** The company and loan fields (US-02). Messages from the API appear next to each field. */
export function DetailsForm({ values, onChange, error }: Props) {
  const field = (name: keyof LoanDetails) => ({
    value: values[name],
    onChange: (e: { target: { value: string } }) => onChange(name, e.target.value),
    errors: error?.errorsFor(name),
  })

  return (
    <fieldset className="details-form">
      <legend>Company and loan details</legend>
      <div className="grid-2">
        <FormField label="Company name" maxLength={200} {...field('companyName')} />
        <FormField label="SSM registration number" inputMode="numeric" hint="12 digits, e.g. 202001012345"
          {...field('ssmRegistrationNumber')} />
        <FormField label="Date of incorporation" type="date" {...field('dateOfIncorporation')} />
        <FormField label="Industry" maxLength={100} {...field('industry')} />
        <FormField label="Annual revenue (RM)" type="number" step="0.01" {...field('annualRevenue')} />
        <FormField label="Requested amount (RM)" type="number" step="0.01"
          hint="RM 20,000 to RM 1,000,000" {...field('requestedAmount')} />
        <FormField label="Tenure (months)" type="number" step="1" hint="6 to 60 months" {...field('tenureMonths')} />
      </div>
      <div className="field">
        <label htmlFor="purpose">Purpose of the loan</label>
        <textarea id="purpose" rows={3} maxLength={1000} value={values.purpose}
          aria-invalid={(error?.errorsFor('purpose').length ?? 0) > 0}
          onChange={(e) => onChange('purpose', e.target.value)} />
        {error?.errorsFor('purpose').map((m) => <p key={m} className="field-errors">{m}</p>)}
      </div>
    </fieldset>
  )
}

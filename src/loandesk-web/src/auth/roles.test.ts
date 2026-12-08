import { describe, expect, it } from 'vitest'
import type { Role } from '../api/types'
import { homePathFor, navItemsFor } from './roles'

const menu = (roles: Role[]) => navItemsFor(roles).map((item) => item.label)

describe('menu per role', () => {
  it('applicant sees only their applications', () => {
    expect(menu(['Applicant'])).toEqual(['My applications'])
  })

  it('loan officer sees the review queue and dashboard, not the approval queue or users (UAT-36)', () => {
    expect(menu(['LoanOfficer'])).toEqual(['Review queue', 'Dashboard'])
  })

  it('approver sees the approval queue and dashboard, not the review queue (UAT-27)', () => {
    expect(menu(['Approver'])).toEqual(['Approval queue', 'Dashboard'])
  })

  it('a user with both staff roles sees both queues and one dashboard link', () => {
    expect(menu(['LoanOfficer', 'Approver'])).toEqual(['Review queue', 'Approval queue', 'Dashboard'])
  })

  it('admin sees only user management', () => {
    expect(menu(['Admin'])).toEqual(['Users'])
  })
})

describe('start page after login', () => {
  it.each<[Role[], string]>([
    [['Applicant'], '/my/applications'],
    [['LoanOfficer'], '/review-queue'],
    [['Approver'], '/approval-queue'],
    [['LoanOfficer', 'Approver'], '/review-queue'],
    [['Admin'], '/admin/users'],
  ])('%j starts at %s', (roles, path) => {
    expect(homePathFor(roles)).toBe(path)
  })
})

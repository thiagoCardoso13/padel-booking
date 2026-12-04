import { expect, type Page } from '@playwright/test'

/** The password the API container was started with for the demo accounts (a throwaway, see docker-compose.yml). */
export const DEMO_PASSWORD = process.env.E2E_DEMO_PASSWORD ?? 'local-demo-password-1'

/** A day in the club's time zone, `offset` days from today. Far enough out that every slot is free and cancelling is allowed. */
export function clubDay(offset: number): string {
  const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'Europe/Madrid' }).format(new Date())
  const date = new Date(`${today}T12:00:00Z`)
  date.setUTCDate(date.getUTCDate() + offset)
  return date.toISOString().slice(0, 10)
}

export async function signIn(page: Page, email: string, password = DEMO_PASSWORD) {
  await page.goto('/login')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(password)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible()
}

/** Every free cell of the grid is a button named "Court 2, 09:00 to 10:30, €20.00". */
export const freeSlots = (page: Page) => page.getByRole('button', { name: /^Court \d, \d\d:\d\d to \d\d:\d\d, €/ })

/** Opens the grid for a day and waits until it has loaded. */
export async function openDay(page: Page, day: string) {
  await page.goto(`/?date=${day}`)
  await expect(freeSlots(page).first()).toBeVisible()
}

/** Holds the first free slot of a day and confirms it. Returns the booking page address. */
export async function bookFirstFreeSlot(page: Page, day: string): Promise<string> {
  await openDay(page, day)
  await freeSlots(page).first().click()
  await expect(page).toHaveURL(/\/bookings\/[0-9a-f-]+$/)
  await page.getByRole('button', { name: 'Confirm booking' }).click()
  await expect(page.getByText('Your court is booked.')).toBeVisible()
  return new URL(page.url()).pathname
}

/** Cancels a confirmed booking from its page, with the two-step confirmation. */
export async function cancelBooking(page: Page, path: string) {
  await page.goto(path)
  await page.getByRole('button', { name: 'Cancel booking' }).click()
  await page.getByRole('button', { name: 'Yes, cancel' }).click()
  await expect(page.getByText('This booking was cancelled.')).toBeVisible()
}

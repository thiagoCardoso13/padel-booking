import { expect, test } from '@playwright/test'
import { cancelBooking, clubDay, DEMO_PASSWORD, freeSlots, openDay, signIn } from './helpers'

test('a visitor signs in, holds a court, confirms it, sees it in My bookings and cancels it', async ({ page }) => {
  const day = clubDay(3)
  await openDay(page, day)

  // Picking a slot without an account goes to sign-in, and comes back to the same day afterwards.
  await freeSlots(page).first().click()
  await expect(page).toHaveURL(/\/login$/)
  await page.getByLabel('Email').fill('lucia@example.com')
  await page.getByLabel('Password').fill(DEMO_PASSWORD)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(new RegExp(`/\\?date=${day}$`))

  // The hold runs for ten minutes and says so.
  await freeSlots(page).first().click()
  await expect(page.getByRole('timer')).toContainText(/Held for you: (9|10):\d\d/)
  await page.getByRole('button', { name: 'Confirm booking' }).click()
  await expect(page.getByText('Your court is booked.')).toBeVisible()
  const path = new URL(page.url()).pathname

  await page.getByRole('link', { name: 'My bookings' }).click()
  await expect(page.locator(`a[href="${path}"]`)).toContainText('Confirmed')

  await cancelBooking(page, path)
  await page.getByRole('link', { name: 'My bookings' }).click()
  await expect(page.locator(`a[href="${path}"]`)).toContainText('Cancelled')
})

test('two players go for the same slot and only the first gets it', async ({ browser }) => {
  const day = clubDay(5)
  const lucia = await (await browser.newContext()).newPage()
  const marc = await (await browser.newContext()).newPage()
  await signIn(lucia, 'lucia@example.com')
  await signIn(marc, 'marc@example.com')

  // Both look at the grid before either clicks, as two people would.
  await openDay(lucia, day)
  await openDay(marc, day)
  const name = (await freeSlots(lucia).first().getAttribute('aria-label'))!

  await lucia.getByRole('button', { name }).click()
  await expect(lucia).toHaveURL(/\/bookings\//)

  await marc.getByRole('button', { name }).click()
  await expect(marc.getByRole('alert')).toContainText('already booked')
  await expect(marc).toHaveURL(new RegExp(`\\?date=${day}`))

  // Lucia lets the slot go and it is free again for Marc.
  await lucia.getByRole('button', { name: 'Release slot' }).click()
  await marc.reload()
  await expect(marc.getByRole('button', { name })).toBeVisible()
  await lucia.context().close()
  await marc.context().close()
})

test('a new player signs up, lands signed in, and can sign out', async ({ page }) => {
  const email = `e2e-${Date.now()}@example.com`
  await page.goto('/register')
  await page.getByLabel('Name').fill('E2E Player')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill('a-long-enough-password')
  await page.getByRole('button', { name: 'Create account' }).click()

  await expect(page.getByText('E2E Player')).toBeVisible()
  await page.getByRole('button', { name: 'Sign out' }).click()
  await expect(page.getByRole('link', { name: 'Sign in' })).toBeVisible()

  // The same email cannot be used twice.
  await page.goto('/register')
  await page.getByLabel('Name').fill('E2E Player')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill('a-long-enough-password')
  await page.getByRole('button', { name: 'Create account' }).click()
  await expect(page.getByRole('alert')).toContainText('already registered')
})

test('a wrong password is refused with a plain message', async ({ page }) => {
  await page.goto('/login')
  await page.getByLabel('Email').fill('lucia@example.com')
  await page.getByLabel('Password').fill('not-the-password')
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('alert')).toContainText('Wrong email or password')
  await expect(page).toHaveURL(/\/login$/)
})

test('a signed-in page stays closed to visitors', async ({ page }) => {
  await page.goto('/bookings')
  await expect(page).toHaveURL(/\/login$/)
})

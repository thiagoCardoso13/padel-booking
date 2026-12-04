import { expect, test } from '@playwright/test'
import { bookFirstFreeSlot, clubDay, signIn } from './helpers'

test('the owner sees a player\'s booking on the day agenda and frees the court', async ({ browser }) => {
  const day = clubDay(7)
  const lucia = await (await browser.newContext()).newPage()
  const owner = await (await browser.newContext()).newPage()
  await signIn(lucia, 'lucia@example.com')
  await signIn(owner, 'owner@example.com')
  const path = await bookFirstFreeSlot(lucia, day)

  await owner.getByRole('link', { name: 'Agenda' }).click()
  await expect(owner.getByRole('heading', { name: 'Day agenda' })).toBeVisible()
  await owner.getByRole('textbox', { name: 'Day' }).fill(day)
  const rows = owner.getByRole('listitem').filter({ hasText: 'Lucia Ferrer' })
  await expect(rows.first()).toBeVisible()
  const before = await rows.count()
  const row = rows.first()

  // Cancelling asks twice.
  await row.getByRole('button', { name: /^Cancel Court/ }).click()
  await row.getByRole('button', { name: 'Confirm cancel' }).click()
  await expect(rows).toHaveCount(before - 1)

  await lucia.goto(path)
  await expect(lucia.getByText('This booking was cancelled.')).toBeVisible()
  await lucia.context().close()
  await owner.context().close()
})

test('players cannot open the agenda', async ({ page }) => {
  await signIn(page, 'lucia@example.com')
  await page.goto('/owner')
  await expect(page.getByRole('alert')).toContainText('for the club owner')
})

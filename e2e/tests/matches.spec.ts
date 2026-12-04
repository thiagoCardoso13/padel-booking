import { expect, test } from '@playwright/test'
import { bookFirstFreeSlot, cancelBooking, clubDay, signIn } from './helpers'

test('an organizer publishes a match, another player joins and leaves, and withdrawing the booking ends it', async ({ browser }) => {
  const lucia = await (await browser.newContext()).newPage()
  const marc = await (await browser.newContext()).newPage()
  await signIn(lucia, 'lucia@example.com')
  await signIn(marc, 'marc@example.com')

  const path = await bookFirstFreeSlot(lucia, clubDay(6))
  try {
    await lucia.getByRole('button', { name: 'Publish match' }).click()
    await expect(lucia.getByText('1 of 4 players')).toBeVisible()

    // Marc finds it on the board (all levels) and takes a seat.
    await marc.goto('/matches')
    await marc.getByRole('checkbox', { name: /accept my level/ }).uncheck()
    const card = marc.getByRole('listitem').filter({ hasText: 'Lucia Ferrer' }).first()
    await card.getByRole('button', { name: 'Join match' }).click()
    await expect(card.getByText('You are in')).toBeVisible()
    await expect(card.getByRole('img', { name: '2 of 4 players' })).toBeVisible()

    await card.getByRole('button', { name: 'Leave' }).click()
    await expect(card.getByRole('button', { name: 'Join match' })).toBeVisible()
    await card.getByRole('button', { name: 'Join match' }).click()
    await expect(card.getByText('You are in')).toBeVisible()
  } finally {
    // Cancelling the booking takes the match with it.
    await cancelBooking(lucia, path)
  }

  await marc.goto('/matches?tab=mine')
  await expect(marc.getByRole('listitem').filter({ hasText: 'Lucia Ferrer' }).first().getByText('Cancelled')).toBeVisible()
  await lucia.context().close()
  await marc.context().close()
})

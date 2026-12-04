import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { match } from '../test/fixtures'
import { lucia, mockApi, renderApp, signIn } from '../test/utils'
import MatchesPage, { MatchCard } from './MatchesPage'

const card = (m = match(), busy = false) => {
  const onAction = vi.fn()
  renderApp(<ul><MatchCard match={m} onAction={onAction} busy={busy} /></ul>)
  return onAction
}

describe('MatchCard buttons', () => {
  it('offers Join on an open match the player is not in', async () => {
    const onAction = card()
    await userEvent.click(screen.getByRole('button', { name: 'Join match' }))
    expect(onAction).toHaveBeenCalledWith('join', 'm1')
    expect(screen.queryByRole('button', { name: 'Leave' })).not.toBeInTheDocument()
  })

  it('offers Leave, not Join, to a player who joined', async () => {
    const onAction = card(match({ joined: true }))
    expect(screen.queryByRole('button', { name: 'Join match' })).not.toBeInTheDocument()
    expect(screen.getByText('You are in')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Leave' }))
    expect(onAction).toHaveBeenCalledWith('leave', 'm1')
  })

  it('lets the organizer withdraw but not leave', async () => {
    const onAction = card(match({ joined: true, organizedByMe: true }))
    expect(screen.queryByRole('button', { name: 'Leave' })).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Withdraw match' }))
    expect(onAction).toHaveBeenCalledWith('cancel', 'm1')
  })

  it('does not offer Join on a full match, and shows its seats', () => {
    card(match({ status: 'Full', playersCount: 4 }))
    expect(screen.queryByRole('button', { name: 'Join match' })).not.toBeInTheDocument()
    expect(screen.getByRole('img', { name: '4 of 4 players' })).toBeInTheDocument()
  })

  it('has no buttons once a match was released', () => {
    card(match({ status: 'Released', joined: true }))
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })

  it('disables the buttons while another action is running', () => {
    card(match(), true)
    expect(screen.getByRole('button', { name: 'Join match' })).toBeDisabled()
  })
})

describe('MatchesPage', () => {
  it('asks for matches that fit the signed-in level and drops the filter when unticked', async () => {
    signIn(lucia)
    const api = mockApi({ 'GET /api/matches?level=4': { json: [match()] }, 'GET /api/matches': { json: [match(), match({ id: 'm2' })] } })
    renderApp(<MatchesPage />, { route: '/matches', path: '/matches' })

    expect(await screen.findAllByText(/Court 1/)).toHaveLength(1)
    await userEvent.click(screen.getByRole('checkbox', { name: /accept my level/ }))
    await waitFor(() => expect(screen.getAllByText(/Court 1/)).toHaveLength(2))
    expect(api.count('GET /api/matches')).toBe(1)
  })

  it('shows a visitor the board without the level filter and without My matches', async () => {
    mockApi({ 'GET /api/matches': { json: [match()] } })
    renderApp(<MatchesPage />, { route: '/matches', path: '/matches' })

    expect(await screen.findByText(/Court 1/)).toBeInTheDocument()
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'My matches' })).toBeDisabled()
  })

  it('says when there is nothing to join', async () => {
    mockApi({ 'GET /api/matches': { json: [] } })
    renderApp(<MatchesPage />, { route: '/matches', path: '/matches' })

    expect(await screen.findByText(/No open matches right now/)).toBeInTheDocument()
  })

  it('joins a match and shows the server message when it is taken meanwhile', async () => {
    signIn(lucia)
    mockApi({
      'GET /api/matches?level=4': { json: [match()] },
      'POST /api/matches/m1/join': { status: 409, json: { title: 'Conflict', detail: 'The match is already full.', code: 'MatchFull' } },
    })
    renderApp(<MatchesPage />, { route: '/matches', path: '/matches' })

    await userEvent.click(await screen.findByRole('button', { name: 'Join match' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('The match is already full.')
  })

  it('lists my matches on the second tab', async () => {
    signIn(lucia)
    mockApi({ 'GET /api/matches?level=4': { json: [] }, 'GET /api/me/matches': { json: [match({ joined: true })] } })
    renderApp(<MatchesPage />, { route: '/matches?tab=mine', path: '/matches' })

    expect(await screen.findByText('You are in')).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'My matches' })).toHaveAttribute('aria-selected', 'true')
  })
})

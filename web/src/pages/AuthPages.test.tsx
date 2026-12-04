import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { lucia, mockApi, renderApp } from '../test/utils'
import { AuthPage } from './AuthPages'

const result = { token: 'jwt-1', expiresAt: '2027-02-10T20:00:00Z', player: lucia }

describe('sign in', () => {
  it('signs in, keeps the token for this tab only and returns to where the visitor was going', async () => {
    const api = mockApi({ 'POST /api/auth/login': { json: result } })
    renderApp(<AuthPage mode="login" />, { route: '/login', path: '/login' })

    await userEvent.type(screen.getByLabelText('Email'), 'lucia@example.com')
    await userEvent.type(screen.getByLabelText('Password'), 'a-long-password')
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    await waitFor(() => expect(screen.getByTestId('where')).not.toHaveTextContent('/login'))
    expect(api.calls[0].body).toEqual({ email: 'lucia@example.com', password: 'a-long-password' })
    expect(sessionStorage.getItem('padel.token')).toBe('jwt-1')
    expect(localStorage.getItem('padel.token')).toBeNull()
  })

  it('shows the server message for a wrong password and stays on the page', async () => {
    mockApi({ 'POST /api/auth/login': { status: 401, json: { title: 'Sign-in failed', detail: 'Wrong email or password.', code: 'InvalidCredentials' } } })
    renderApp(<AuthPage mode="login" />, { route: '/login', path: '/login' })

    await userEvent.type(screen.getByLabelText('Email'), 'lucia@example.com')
    await userEvent.type(screen.getByLabelText('Password'), 'nope')
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Wrong email or password.')
    expect(sessionStorage.getItem('padel.token')).toBeNull()
    expect(screen.getByTestId('where')).toHaveTextContent('/login')
  })

  it('explains a rate limit', async () => {
    mockApi({ 'POST /api/auth/login': { status: 429, json: undefined } })
    renderApp(<AuthPage mode="login" />, { route: '/login', path: '/login' })

    await userEvent.type(screen.getByLabelText('Email'), 'a@b.co')
    await userEvent.type(screen.getByLabelText('Password'), 'x')
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Too many attempts')
  })
})

describe('sign up', () => {
  it('sends the new member with a numeric level', async () => {
    const api = mockApi({ 'POST /api/auth/register': { status: 201, json: result } })
    renderApp(<AuthPage mode="register" />, { route: '/register', path: '/register' })

    await userEvent.type(screen.getByLabelText('Name'), 'Lucia Ferrer')
    await userEvent.type(screen.getByLabelText('Email'), 'lucia@example.com')
    await userEvent.type(screen.getByLabelText('Password'), 'a-long-password')
    await userEvent.click(screen.getByRole('button', { name: 'Create account' }))

    await waitFor(() => expect(api.calls).toHaveLength(1))
    expect(api.calls[0].body).toEqual({ name: 'Lucia Ferrer', email: 'lucia@example.com', password: 'a-long-password', level: 3 })
  })

  it('puts each server complaint next to its field', async () => {
    mockApi({ 'POST /api/auth/register': { status: 400, json: { title: 'Bad', errors: { Password: ["'Password' must be at least 10 characters."], Email: ['Not valid.'] } } } })
    renderApp(<AuthPage mode="register" />, { route: '/register', path: '/register' })

    await userEvent.type(screen.getByLabelText('Name'), 'Lucia')
    await userEvent.type(screen.getByLabelText('Email'), 'nope')
    await userEvent.type(screen.getByLabelText('Password'), 'short')
    await userEvent.click(screen.getByRole('button', { name: 'Create account' }))

    expect(await screen.findByText(/at least 10 characters/)).toBeInTheDocument()
    // The complaint sits inside the label, so the accessible name starts with the field name.
    expect(screen.getByLabelText(/^Password/)).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText(/^Email/)).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText(/^Name/)).not.toHaveAttribute('aria-invalid')
  })

  it('says when the email is already registered', async () => {
    mockApi({ 'POST /api/auth/register': { status: 409, json: { title: 'Conflict', detail: 'That email is already registered.', code: 'EmailTaken' } } })
    renderApp(<AuthPage mode="register" />, { route: '/register', path: '/register' })

    await userEvent.type(screen.getByLabelText('Name'), 'Lucia')
    await userEvent.type(screen.getByLabelText('Email'), 'lucia@example.com')
    await userEvent.type(screen.getByLabelText('Password'), 'a-long-password')
    await userEvent.click(screen.getByRole('button', { name: 'Create account' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('already registered')
  })
})

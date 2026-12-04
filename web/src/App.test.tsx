import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import App from './App'

test('shows the API as online when the health check answers ok', async () => {
  render(<App check={async () => ({ status: 'ok' })} />)
  expect(await screen.findByText('API: online')).toBeInTheDocument()
})

test('shows the API as unreachable when the health check fails', async () => {
  render(<App check={async () => Promise.reject(new Error('boom'))} />)
  expect(await screen.findByText('API: unreachable')).toBeInTheDocument()
})

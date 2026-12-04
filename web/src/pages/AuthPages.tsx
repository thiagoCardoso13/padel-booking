import { useState, type FormEvent } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { ApiError } from '../api/client'
import { useAuth } from '../auth/AuthContext'

type Mode = 'login' | 'register'

function Field({ label, name, errors, ...input }: { label: string; name: string; errors?: string[] } & React.InputHTMLAttributes<HTMLInputElement>) {
  return (
    <label className="field">
      <span>{label}</span>
      <input name={name} aria-invalid={errors ? true : undefined} aria-describedby={errors ? `${name}-error` : undefined} {...input} />
      {errors && <span id={`${name}-error`} className="field-error">{errors.join(' ')}</span>}
    </label>
  )
}

/** The server names fields like "Email"; match them ignoring case. */
const fieldErrors = (error: ApiError | null, name: string) =>
  error?.errors && Object.entries(error.errors).find(([k]) => k.toLowerCase() === name)?.[1]

export function AuthPage({ mode }: { mode: Mode }) {
  const { login, register } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const from = (location.state as { from?: string } | null)?.from ?? '/'
  const [error, setError] = useState<ApiError | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const get = (k: string) => String(form.get(k) ?? '')
    setBusy(true)
    setError(null)
    try {
      if (mode === 'login') await login(get('email'), get('password'))
      else await register({ name: get('name'), email: get('email'), password: get('password'), level: Number(get('level')) })
      navigate(from, { replace: true })
    } catch (e) {
      setError(e instanceof ApiError ? e : new ApiError(0, 'Something went wrong. Try again.'))
    } finally {
      setBusy(false)
    }
  }

  const showMessage = error && !error.errors
  return (
    <section className="narrow">
      <h1>{mode === 'login' ? 'Sign in' : 'Join the club'}</h1>
      <form onSubmit={submit} noValidate>
        {mode === 'register' && <Field label="Name" name="name" autoComplete="name" required errors={fieldErrors(error, 'name')} />}
        <Field label="Email" name="email" type="email" autoComplete="email" required errors={fieldErrors(error, 'email')} />
        <Field
          label="Password"
          name="password"
          type="password"
          autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
          required
          errors={fieldErrors(error, 'password')}
        />
        {mode === 'register' && (
          <>
            <Field label="Your level (1.0 beginner to 7.0 pro)" name="level" type="number" min={1} max={7} step={0.5} defaultValue={3} required errors={fieldErrors(error, 'level')} />
            <p className="muted">At least 10 characters for the password.</p>
          </>
        )}
        {showMessage && <p role="alert" className="banner banner-error">{error.message}</p>}
        <button type="submit" className="button" disabled={busy}>
          {busy ? 'One moment…' : mode === 'login' ? 'Sign in' : 'Create account'}
        </button>
      </form>
      <p className="muted">
        {mode === 'login' ? (
          <>New here? <Link to="/register" state={{ from }}>Create an account</Link></>
        ) : (
          <>Already a member? <Link to="/login" state={{ from }}>Sign in</Link></>
        )}
      </p>
    </section>
  )
}

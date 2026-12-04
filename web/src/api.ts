export type Health = { status: string }

export async function getHealth(fetchFn: typeof fetch = fetch): Promise<Health> {
  const response = await fetchFn('/api/health')
  if (!response.ok) throw new Error(`Health check failed: ${response.status}`)
  return (await response.json()) as Health
}

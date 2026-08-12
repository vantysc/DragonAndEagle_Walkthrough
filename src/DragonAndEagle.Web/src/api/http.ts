async function unwrap<T>(response: Response, path: string): Promise<T> {
  if (!response.ok) {
    throw new Error(`${path} 回傳 ${response.status}`)
  }

  return response.json() as Promise<T>
}

export async function getJson<T>(path: string): Promise<T> {
  const response = await fetch(path, { headers: { Accept: 'application/json' } })

  return unwrap<T>(response, path)
}

export async function postJson<T>(path: string, body: unknown): Promise<T> {
  const response = await fetch(path, {
    method: 'POST',
    headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })

  return unwrap<T>(response, path)
}

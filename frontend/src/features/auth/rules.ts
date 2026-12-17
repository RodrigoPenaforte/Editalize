const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

export function emailProblems(value: string): string[] {
  const email = value.trim()
  if (!email) {
    return ['Informe o e-mail.']
  }

  if (!emailPattern.test(email)) {
    return ['Informe um e-mail válido.']
  }

  return []
}

export function passwordProblems(value: string): string[] {
  if (!value) {
    return ['Informe a senha.']
  }

  const problems: string[] = []
  if (value.length < 8) {
    problems.push('A senha precisa ter pelo menos 8 caracteres.')
  }

  if (!/[A-Z]/.test(value)) {
    problems.push('A senha precisa ter uma letra maiúscula.')
  }

  if (!/[a-z]/.test(value)) {
    problems.push('A senha precisa ter uma letra minúscula.')
  }

  if (!/[0-9]/.test(value)) {
    problems.push('A senha precisa ter um número.')
  }

  if (!/[^A-Za-z0-9]/.test(value)) {
    problems.push('A senha precisa ter um caractere especial.')
  }

  return problems
}

export function confirmationProblems(password: string, confirmation: string): string[] {
  if (!confirmation) {
    return ['Confirme a senha.']
  }

  if (password !== confirmation) {
    return ['A confirmação da senha não confere.']
  }

  return []
}

export function fieldErrors(errors: Record<string, string[]>, name: string): string[] {
  const match = Object.entries(errors).find(([key]) => key.toLowerCase() === name.toLowerCase())
  return match?.[1] ?? []
}

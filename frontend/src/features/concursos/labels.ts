export const situations = [
  { value: 'Preparing', title: 'Em preparação' },
  { value: 'RegistrationOpen', title: 'Inscrições abertas' },
  { value: 'WaitingExam', title: 'Aguardando a prova' },
  { value: 'ExamDone', title: 'Prova realizada' },
  { value: 'Closed', title: 'Encerrado' },
]

export const regions = [
  'Nacional',
  'Norte',
  'Nordeste',
  'Centro-Oeste',
  'Sudeste',
  'Sul',
  'AC', 'AL', 'AP', 'AM', 'BA', 'CE', 'DF', 'ES', 'GO', 'MA', 'MT', 'MS', 'MG',
  'PA', 'PB', 'PR', 'PE', 'PI', 'RJ', 'RN', 'RS', 'RO', 'RR', 'SC', 'SP', 'SE', 'TO',
]

export function situationLabel(value: string): string {
  return situations.find((item) => item.value === value)?.title ?? value
}

export function formatDate(value: string | null): string {
  if (!value) {
    return 'Ainda não informada'
  }

  const [year, month, day] = value.slice(0, 10).split('-')
  if (!year || !month || !day) {
    return value
  }

  return `${day}/${month}/${year}`
}

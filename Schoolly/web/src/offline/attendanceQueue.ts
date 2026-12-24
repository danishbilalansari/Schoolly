export interface OfflineAttendanceItem {
  id: string
  sectionId: string
  date: string
  enrollmentId: string
  status: 'present' | 'absent' | 'late' | 'excused'
  queuedAt: string
}

const STORAGE_KEY = 'schoolly_offline_attendance_queue'

export function readOfflineQueue(): OfflineAttendanceItem[] {
  try {
    const raw = localStorage.getItem(STORAGE_KEY)
    return raw ? (JSON.parse(raw) as OfflineAttendanceItem[]) : []
  } catch {
    return []
  }
}

export function enqueueAttendance(item: Omit<OfflineAttendanceItem, 'id' | 'queuedAt'>): OfflineAttendanceItem[] {
  const next: OfflineAttendanceItem[] = [
    ...readOfflineQueue(),
    { ...item, id: crypto.randomUUID(), queuedAt: new Date().toISOString() },
  ]
  localStorage.setItem(STORAGE_KEY, JSON.stringify(next))
  return next
}

export function clearOfflineQueue(): void {
  localStorage.removeItem(STORAGE_KEY)
}

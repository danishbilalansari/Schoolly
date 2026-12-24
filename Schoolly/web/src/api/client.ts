export interface CampusDto {
  id: string
  schoolId: string
  name: string
  code: string
  isMain: boolean
}

export interface StudentSummaryDto {
  id: string
  schoolId: string
  campusId: string
  admissionNo: string
  fullName: string
  status: string
}

export interface CreateStudentRequest {
  campusId: string
  admissionNo: string
  firstName: string
  lastName?: string
  dateOfBirth: string
  gender?: string
  admissionDate: string
}

export interface ExamSummaryDto {
  id: string
  academicYearId: string
  name: string
  status: string
  campusId: string | null
  publishedAt: string | null
}

export interface InvoiceSummaryDto {
  id: string
  schoolId: string
  campusId: string
  studentId: string
  invoiceNo: string
  totalAmount: number
  balanceDue: number
  currency: string
  status: string
  dueDate: string
}

export interface LoginResponse {
  accessToken: string
  refreshToken: string
  expiresInSeconds: number
  userId: string
  schoolId: string
  allCampuses: boolean
  campusIds: string[]
}

export class ApiClient {
  private readonly baseUrl: string
  private readonly getToken: () => string | null

  constructor(baseUrl = '/api/v1', getToken: () => string | null = () => null) {
    this.baseUrl = baseUrl.replace(/\/$/, '')
    this.getToken = getToken
  }

  private async request<T>(path: string, init: RequestInit = {}): Promise<T> {
    const token = this.getToken()
    const headers = new Headers(init.headers)
    headers.set('Content-Type', 'application/json')
    if (token) {
      headers.set('Authorization', `Bearer ${token}`)
    }

    const res = await fetch(`${this.baseUrl}${path}`, { ...init, headers })
    if (!res.ok) {
      throw new Error(`API ${res.status}: ${res.statusText}`)
    }

    return res.json() as Promise<T>
  }

  login(email: string, password: string, schoolId?: string): Promise<LoginResponse> {
    return this.request<LoginResponse>('/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password, schoolId }),
    })
  }

  listCampuses(): Promise<CampusDto[]> {
    return this.request<CampusDto[]>('/campuses')
  }

  listStudents(limit = 50): Promise<StudentSummaryDto[]> {
    return this.request<StudentSummaryDto[]>(`/students?limit=${limit}`)
  }

  createStudent(body: CreateStudentRequest): Promise<StudentSummaryDto> {
    return this.request<StudentSummaryDto>('/students', {
      method: 'POST',
      body: JSON.stringify(body),
    })
  }

  listExams(): Promise<ExamSummaryDto[]> {
    return this.request<ExamSummaryDto[]>('/exams')
  }

  listInvoices(limit = 100): Promise<InvoiceSummaryDto[]> {
    return this.request<InvoiceSummaryDto[]>(`/invoices?limit=${limit}`)
  }
}

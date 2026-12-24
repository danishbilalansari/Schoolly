import { useEffect, useMemo, useState, type FormEvent } from 'react'
import {
  ApiClient,
  type CampusDto,
  type ExamSummaryDto,
  type InvoiceSummaryDto,
  type StudentSummaryDto,
} from './api/client'
import './App.css'

type Locale = 'en' | 'ur'
type Tab = 'overview' | 'campuses' | 'students' | 'exams' | 'invoices'

const COPY = {
  en: {
    brand: 'Schoolly',
    tagline: 'Multi-tenant School Management SaaS',
    switchLang: 'اردو',
    signIn: 'Sign in',
    signOut: 'Sign out',
    email: 'Email',
    password: 'Password',
    branchLabel: 'Branch',
    allBranches: 'All Branches',
    tabs: {
      overview: 'Overview',
      campuses: 'Campuses',
      students: 'Students',
      exams: 'Exams',
      invoices: 'Invoices',
    },
    statusTitle: 'Schoolly Workspace',
    statusBody: 'Connected modular monolith (.NET 9 + PostgreSQL 16 RLS + React TypeScript RTL).',
    apiOnline: 'API connected',
    apiOffline: 'API offline (start backend on :5100)',
    cards: [
      { title: 'Tenancy & RLS', desc: 'school_id + campus_id fail-closed per transaction.' },
      { title: 'Access Control', desc: '223 permissions, 27 role templates, 15 policies.' },
      { title: 'Phases 01–05 Wired', desc: 'Auth, Campuses, Academic Setup, Students, Attendance, Exams, Invoices.' },
    ],
    refresh: 'Refresh',
    empty: 'Sign in to load data for your school and branch scope.',
    noRecords: 'No records found.',
    colName: 'Name',
    colCode: 'Code',
    colMain: 'Main',
    colAdmNo: 'Admission No',
    colStatus: 'Status',
    colInvoiceNo: 'Invoice No',
    colTotal: 'Total',
    colDue: 'Due Date',
    yes: 'Yes',
    no: 'No',
  },
  ur: {
    brand: 'اسکولی',
    tagline: 'ملٹی ٹیننٹ اسکول مینجمنٹ سافٹ ویئر',
    switchLang: 'English',
    signIn: 'لاگ ان',
    signOut: 'لاگ آؤٹ',
    email: 'ای میل',
    password: 'پاس ورڈ',
    branchLabel: 'برانچ',
    allBranches: 'تمام برانچز',
    tabs: {
      overview: 'جائزہ',
      campuses: 'کیمپس',
      students: 'طلباء',
      exams: 'امتحانات',
      invoices: 'چالان / انوائس',
    },
    statusTitle: 'اسکولی ورک اسپیس',
    statusBody: 'ماڈیولر مونولیتھ (.NET 9 + PostgreSQL 16 RLS + React TypeScript RTL)۔',
    apiOnline: 'API منسلک ہے',
    apiOffline: 'API آف لائن (بیک اینڈ :5100 پر چلائیں)',
    cards: [
      { title: 'ٹیننسی اور RLS', desc: 'school_id اور campus_id کے ساتھ محفوظ تنہائی۔' },
      { title: 'رسائی کا کنٹرول', desc: '223 اجازتیں، 27 رول ٹیمپلیٹس، 15 پالیسیاں۔' },
      { title: 'فیز 01 تا 05 منسلک', desc: 'لاگ ان، کیمپس، طلباء، حاضری، امتحانات، چالان۔' },
    ],
    refresh: 'تازہ کریں',
    empty: 'ڈیٹا لوڈ کرنے کے لیے لاگ ان کریں۔',
    noRecords: 'کوئی ریکارڈ نہیں ملا۔',
    colName: 'نام',
    colCode: 'کوڈ',
    colMain: 'مرکزی',
    colAdmNo: 'داخلہ نمبر',
    colStatus: 'حیثیت',
    colInvoiceNo: 'انوائس نمبر',
    colTotal: 'کل رقم',
    colDue: 'آخری تاریخ',
    yes: 'ہاں',
    no: 'نہیں',
  },
} as const

export function App() {
  const [locale, setLocale] = useState<Locale>('en')
  const [tab, setTab] = useState<Tab>(() => {
    const hash = window.location.hash.replace('#', '') as Tab
    return ['overview', 'campuses', 'students', 'exams', 'invoices'].includes(hash) ? hash : 'overview'
  })
  const [apiStatus, setApiStatus] = useState<'checking' | 'online' | 'offline'>('checking')
  const [token, setToken] = useState<string | null>(null)
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [campuses, setCampuses] = useState<CampusDto[]>([])
  const [students, setStudents] = useState<StudentSummaryDto[]>([])
  const [exams, setExams] = useState<ExamSummaryDto[]>([])
  const [invoices, setInvoices] = useState<InvoiceSummaryDto[]>([])
  const [error, setError] = useState<string | null>(null)

  const api = useMemo(() => new ApiClient('/api/v1', () => token), [token])
  const t = COPY[locale]

  useEffect(() => {
    document.documentElement.lang = locale
    document.documentElement.dir = locale === 'ur' ? 'rtl' : 'ltr'
  }, [locale])

  useEffect(() => {
    const onHashChange = () => {
      const hash = window.location.hash.replace('#', '') as Tab
      if (['overview', 'campuses', 'students', 'exams', 'invoices'].includes(hash)) {
        setTab(hash)
      }
    }
    window.addEventListener('hashchange', onHashChange)
    return () => window.removeEventListener('hashchange', onHashChange)
  }, [])

  useEffect(() => {
    const controller = new AbortController()
    fetch('/api/v1/system/info', { signal: controller.signal })
      .then((res) => setApiStatus(res.ok ? 'online' : 'offline'))
      .catch((err) => {
        if (err instanceof DOMException && err.name === 'AbortError') return
        setApiStatus('offline')
      })
    return () => controller.abort()
  }, [])

  const handleLogin = async (e: FormEvent) => {
    e.preventDefault()
    setError(null)
    try {
      const res = await api.login(email, password)
      setToken(res.accessToken)
      setPassword('')
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Login failed')
    }
  }

  const loadTab = async (target: Tab) => {
    setError(null)
    if (!token) return
    try {
      if (target === 'campuses') setCampuses(await api.listCampuses())
      if (target === 'students') setStudents(await api.listStudents(50))
      if (target === 'exams') setExams(await api.listExams())
      if (target === 'invoices') setInvoices(await api.listInvoices(100))
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Request failed')
    }
  }

  return (
    <div className="shell">
      <header className="topbar">
        <div className="brand-group">
          <span className="brand-name">{t.brand}</span>
          <span className="brand-tagline">{t.tagline}</span>
        </div>
        <div className="controls">
          <span className={`badge ${apiStatus === 'online' ? 'badge-ok' : 'badge-warn'}`}>
            {apiStatus === 'online' ? t.apiOnline : t.apiOffline}
          </span>
          {token && (
            <button
              type="button"
              className="btn-secondary"
              onClick={() => {
                setToken(null)
                setCampuses([])
                setStudents([])
                setExams([])
                setInvoices([])
                setEmail('')
                setPassword('')
                setError(null)
              }}
            >
              {t.signOut}
            </button>
          )}
          <button
            type="button"
            className="lang-btn"
            onClick={() => setLocale(locale === 'en' ? 'ur' : 'en')}
          >
            {t.switchLang}
          </button>
        </div>
      </header>

      <nav className="tabs" aria-label="Primary">
        {(['overview', 'campuses', 'students', 'exams', 'invoices'] as Tab[]).map((key) => (
          <button
            key={key}
            type="button"
            className={`tab-btn ${tab === key ? 'active' : ''}`}
            onClick={() => {
              window.location.hash = key
              setTab(key)
              void loadTab(key)
            }}
          >
            {t.tabs[key]}
          </button>
        ))}
      </nav>

      <main className="main">
        {tab === 'overview' && (
          <>
            <section className="hero">
              <h1>{t.statusTitle}</h1>
              <p>{t.statusBody}</p>
            </section>
            {!token && (
              <section className="panel">
                <h2>{t.signIn}</h2>
                {error && <p className="error-msg" role="alert">{error}</p>}
                <form onSubmit={(e) => void handleLogin(e)} style={{ display: 'flex', flexWrap: 'wrap', gap: '0.75rem', alignItems: 'center' }}>
                  <input
                    type="email"
                    required
                    aria-label={t.email}
                    placeholder={t.email}
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    className="btn-secondary"
                  />
                  <input
                    type="password"
                    required
                    aria-label={t.password}
                    placeholder={t.password}
                    value={password}
                    onChange={(e) => setPassword(e.target.value)}
                    className="btn-secondary"
                  />
                  <button type="submit" className="lang-btn">{t.signIn}</button>
                </form>
              </section>
            )}
            <section className="grid">
              {t.cards.map((card) => (
                <article key={card.title} className="card">
                  <h2>{card.title}</h2>
                  <p>{card.desc}</p>
                </article>
              ))}
            </section>
          </>
        )}

        {tab === 'campuses' && (
          <section className="panel">
            <div className="panel-header">
              <h2>{t.tabs.campuses}</h2>
              <button type="button" className="btn-secondary" disabled={!token} onClick={() => void loadTab('campuses')}>{t.refresh}</button>
            </div>
            {error && <p className="error-msg">{error}</p>}
            {campuses.length === 0 ? <p className="muted">{token ? t.noRecords : t.empty}</p> : (
              <table className="data-table">
                <thead><tr><th>{t.colName}</th><th>{t.colCode}</th><th>{t.colMain}</th></tr></thead>
                <tbody>
                  {campuses.map((c) => (
                    <tr key={c.id}><td>{c.name}</td><td>{c.code}</td><td>{c.isMain ? t.yes : t.no}</td></tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>
        )}

        {tab === 'students' && (
          <section className="panel">
            <div className="panel-header">
              <h2>{t.tabs.students}</h2>
              <button type="button" className="btn-secondary" disabled={!token} onClick={() => void loadTab('students')}>{t.refresh}</button>
            </div>
            {error && <p className="error-msg">{error}</p>}
            {students.length === 0 ? <p className="muted">{token ? t.noRecords : t.empty}</p> : (
              <table className="data-table">
                <thead><tr><th>{t.colAdmNo}</th><th>{t.colName}</th><th>{t.colStatus}</th></tr></thead>
                <tbody>
                  {students.map((s) => (
                    <tr key={s.id}><td>{s.admissionNo}</td><td>{s.fullName}</td><td>{s.status}</td></tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>
        )}

        {tab === 'exams' && (
          <section className="panel">
            <div className="panel-header">
              <h2>{t.tabs.exams}</h2>
              <button type="button" className="btn-secondary" disabled={!token} onClick={() => void loadTab('exams')}>{t.refresh}</button>
            </div>
            {error && <p className="error-msg">{error}</p>}
            {exams.length === 0 ? <p className="muted">{token ? t.noRecords : t.empty}</p> : (
              <table className="data-table">
                <thead><tr><th>{t.colName}</th><th>{t.colStatus}</th></tr></thead>
                <tbody>
                  {exams.map((ex) => (
                    <tr key={ex.id}><td>{ex.name}</td><td>{ex.status}</td></tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>
        )}

        {tab === 'invoices' && (
          <section className="panel">
            <div className="panel-header">
              <h2>{t.tabs.invoices}</h2>
              <button type="button" className="btn-secondary" disabled={!token} onClick={() => void loadTab('invoices')}>{t.refresh}</button>
            </div>
            {error && <p className="error-msg">{error}</p>}
            {invoices.length === 0 ? <p className="muted">{token ? t.noRecords : t.empty}</p> : (
              <table className="data-table">
                <thead><tr><th>{t.colInvoiceNo}</th><th>{t.colTotal}</th><th>{t.colDue}</th><th>{t.colStatus}</th></tr></thead>
                <tbody>
                  {invoices.map((inv) => (
                    <tr key={inv.id}><td>{inv.invoiceNo}</td><td>{inv.currency} {inv.totalAmount}</td><td>{inv.dueDate}</td><td>{inv.status}</td></tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>
        )}
      </main>
    </div>
  )
}

export default App

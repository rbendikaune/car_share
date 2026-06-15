import * as signalR from '@microsoft/signalr'

interface ServiceStatus { name: string; state: string; pid: number | null; url: string | null; watch: boolean; startedAt: string | null }
interface LogLine { service: string; stream: string; text: string; timestampMs: number }
interface Span { traceId: string; spanId: string; parentSpanId: string | null; service: string; name: string; kind: string; startMs: number; durationMs: number; requestId: string | null; statusCode: string | null; attributes: Record<string, string> }
interface OtelLog { service: string; severity: string; body: string; traceId: string | null; requestId: string | null; timeMs: number; attributes: Record<string, string> }

const $ = (id: string) => document.getElementById(id)!
const servicesEl = $('services')
const logsEl = $('logs')
const tracesEl = $('traces')
const connEl = $('conn')
const logFilter = $('log-filter') as HTMLInputElement

const api = (path: string, init?: RequestInit) => fetch(path, { method: 'POST', ...init })

// ---- Services ---------------------------------------------------------------
const services = new Map<string, ServiceStatus>()

function renderServices() {
  servicesEl.innerHTML = ''
  if (services.size === 0) { servicesEl.innerHTML = '<div class="empty">No services configured.</div>'; return }
  for (const s of services.values()) {
    const div = document.createElement('div')
    div.className = 'svc'
    div.innerHTML = `
      <div class="row">
        <span class="name">${s.name}</span>
        <span class="state ${s.state}">${s.state}${s.pid ? ' · pid ' + s.pid : ''}</span>
      </div>
      ${s.url ? `<a href="${s.url}" target="_blank" rel="noreferrer">${s.url}</a>` : ''}
      <div class="actions">
        <button data-act="start" data-svc="${s.name}">▶ start</button>
        <button data-act="stop" data-svc="${s.name}">■ stop</button>
        <button data-act="restart" data-svc="${s.name}">↻ restart</button>
      </div>`
    servicesEl.appendChild(div)
  }
}

servicesEl.addEventListener('click', (e) => {
  const btn = (e.target as HTMLElement).closest('button')
  if (!btn) return
  const act = btn.dataset.act, svc = btn.dataset.svc
  if (act && svc) api(`/api/services/${svc}/${act}`)
})

$('start-all').addEventListener('click', () => api('/api/services/start-all'))
$('stop-all').addEventListener('click', () => api('/api/services/stop-all'))

// ---- Logs -------------------------------------------------------------------
function appendLog(line: LogLine) {
  const filter = logFilter.value.toLowerCase()
  if (filter && !(`${line.service} ${line.text}`.toLowerCase().includes(filter))) return
  const div = document.createElement('div')
  div.className = 'log' + (line.stream === 'err' ? ' err' : '')
  const ts = new Date(line.timestampMs).toLocaleTimeString()
  div.innerHTML = `<span class="ts">${ts}</span> <span class="svc-tag">[${line.service}]</span> ${escapeHtml(line.text)}`
  logsEl.appendChild(div)
  trimChildren(logsEl, 1000)
  stickToBottom(logsEl)
}

// ---- Traces grouped by request id (fallback: trace id) ----------------------
const traceGroups = new Map<string, { el: HTMLElement; spansEl: HTMLElement; minStart: number }>()

function groupKey(span: Span) { return span.requestId ?? span.traceId }

function appendSpan(span: Span) {
  const key = groupKey(span)
  let group = traceGroups.get(key)
  if (!group) {
    const el = document.createElement('div')
    el.className = 'trace'
    el.innerHTML = `<div>${span.requestId ? `<span class="rid">request ${short(span.requestId)}</span>` : `<span class="tid">trace ${short(span.traceId)}</span>`}</div>`
    const spansEl = document.createElement('div')
    el.appendChild(spansEl)
    tracesEl.appendChild(el)
    group = { el, spansEl, minStart: span.startMs }
    traceGroups.set(key, group)
    trimGroups()
  }
  const row = document.createElement('div')
  row.className = 'span'
  const offset = Math.max(0, Math.round(span.startMs - group.minStart))
  row.innerHTML = `<span class="nm">${escapeHtml(span.service)} · ${escapeHtml(span.name)}</span>
    <span class="meta">+${offset}ms · ${span.durationMs.toFixed(1)}ms${span.statusCode && span.statusCode !== 'Unset' ? ' · ' + span.statusCode : ''}</span>`
  group.spansEl.appendChild(row)
  stickToBottom(tracesEl)
}

function appendOtelLog(log: OtelLog) {
  const key = log.requestId ?? log.traceId
  if (!key) return
  const group = traceGroups.get(key)
  if (!group) return
  const row = document.createElement('div')
  row.className = 'span'
  row.innerHTML = `<span class="nm">📝 ${escapeHtml(log.service)} · ${escapeHtml(log.body)}</span><span class="meta">${log.severity}</span>`
  group.spansEl.appendChild(row)
}

function trimGroups() {
  while (traceGroups.size > 40) {
    const oldest = traceGroups.keys().next().value as string
    traceGroups.get(oldest)?.el.remove()
    traceGroups.delete(oldest)
  }
}

// ---- helpers ----------------------------------------------------------------
function escapeHtml(s: string) { return s.replace(/[&<>]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;' }[c]!)) }
function short(s: string) { return s.length > 12 ? s.slice(0, 12) + '…' : s }
function stickToBottom(el: HTMLElement) { if (el.scrollHeight - el.scrollTop - el.clientHeight < 120) el.scrollTop = el.scrollHeight }
function trimChildren(el: HTMLElement, max: number) { while (el.childElementCount > max) el.firstElementChild!.remove() }

// ---- SignalR ----------------------------------------------------------------
const connection = new signalR.HubConnectionBuilder()
  .withUrl('/hub/dev')
  .withAutomaticReconnect()
  .configureLogging(signalR.LogLevel.Warning)
  .build()

connection.on('serviceStatus', (s: ServiceStatus) => { services.set(s.name, s); renderServices() })
connection.on('processLog', appendLog)
connection.on('span', appendSpan)
connection.on('otelLog', appendOtelLog)
connection.on('metric', () => { /* metrics available; not rendered in this minimal view */ })

connection.onreconnecting(() => setConn(false))
connection.onreconnected(() => setConn(true))

function setConn(up: boolean) {
  connEl.textContent = up ? 'connected' : 'disconnected'
  connEl.className = 'conn' + (up ? ' up' : '')
}

async function start() {
  try {
    await connection.start()
    setConn(true)
    const list: ServiceStatus[] = await (await fetch('/api/services')).json()
    list.forEach((s) => services.set(s.name, s))
    renderServices()
  } catch {
    setConn(false)
    setTimeout(start, 2000)
  }
}

start()

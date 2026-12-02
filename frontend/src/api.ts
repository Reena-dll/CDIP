export type Status = 'Pending' | 'Processing' | 'Completed' | 'PartiallyCompleted' | 'Failed';
export type ErrorType = 'Validation' | 'Duplicate';
export interface Job { id: string; processNumber: string; fileName: string; fileSize: number; status: Status; totalRows: number | null; processedRows: number; successfulRows: number; failedRows: number; duplicateRows: number; progressPercentage: number | null; failureReason: string | null; createdAt: string; updatedAt: string; startedAt: string | null; completedAt: string | null; durationSeconds: number | null }
export interface Page<T> { items: T[]; page: number; pageSize: number; totalCount: number; totalPages: number; hasNextPage: boolean }
export interface ErrorRow { id: string; rowNumber: number; customerId: string | null; errorType: ErrorType; originalRowData: string; details: { errorCode: string; errorMessage: string; invalidField: string | null }[]; createdAt: string }
export interface Summary { totalImports: number; pendingImports: number; processingImports: number; completedImports: number; partiallyCompletedImports: number; failedImports: number; processedRows: number; successfulRows: number; failedRows: number; duplicateRows: number }
export interface UploadResult { importJobId: string; processNumber: string; status: Status; createdAt: string; isDuplicateUpload: boolean }
const base = (import.meta.env.VITE_API_BASE_URL || 'http://localhost:5080/api').replace(/\/$/, '');
export const isActive = (status: Status) => status === 'Pending' || status === 'Processing';
async function responseError(response: Response) { if (response.status === 401) return new Error('API anahtarı geçersiz. Oturumu kapatıp yeniden giriş yapın.'); const body = await response.json().catch(() => null); return new Error(body?.detail || body?.title || `İstek başarısız (HTTP ${response.status}).`); }
async function request<T>(key: string, path: string, signal?: AbortSignal): Promise<T> { const response = await fetch(`${base}${path}`, {headers: {'X-Api-Key':key}, signal, cache:'no-store'}); if (!response.ok) throw await responseError(response); return response.json() as Promise<T>; }
export const api = {
  summary: (key: string, signal?: AbortSignal) => request<Summary>(key,'/imports/summary',signal),
  history: (key: string, page: number, status: string, signal?: AbortSignal) => request<Page<Job>>(key,`/imports?page=${page}&pageSize=20${status ? `&status=${encodeURIComponent(status)}` : ''}`,signal),
  detail: (key: string, id: string, signal?: AbortSignal) => request<Job>(key,`/imports/${encodeURIComponent(id)}`,signal),
  errors: (key: string, id: string, page: number, type: string, signal?: AbortSignal) => request<Page<ErrorRow>>(key,`/imports/${encodeURIComponent(id)}/errors?page=${page}&pageSize=20${type ? `&errorType=${encodeURIComponent(type)}` : ''}`,signal),
  upload(key: string, file: File, progress: (percent: number | null) => void, signal: AbortSignal): Promise<UploadResult> {
    return new Promise((resolve,reject) => {
      const xhr = new XMLHttpRequest(); const form = new FormData(); form.append('file',file);
      xhr.open('POST',`${base}/imports`); xhr.setRequestHeader('X-Api-Key',key); xhr.responseType='json';
      const cancel = () => xhr.abort();
      xhr.upload.onprogress = event => progress(event.lengthComputable ? Math.round(event.loaded/event.total*100) : null);
      xhr.onload = () => { if (xhr.status === 200 || xhr.status === 202) resolve(xhr.response as UploadResult); else reject(new Error(xhr.status===401 ? 'API anahtarı geçersiz.' : xhr.response?.detail || xhr.response?.title || `Yükleme başarısız (HTTP ${xhr.status}).`)); };
      xhr.onerror = () => reject(new Error('API bağlantısı kurulamadı.')); xhr.onabort = () => reject(new DOMException('Yükleme iptal edildi.','AbortError'));
      xhr.onloadend = () => signal.removeEventListener('abort',cancel);
      if (signal.aborted) { reject(new DOMException('Yükleme iptal edildi.','AbortError')); return; }
      signal.addEventListener('abort',cancel,{once:true}); xhr.send(form);
    });
  },
  async download(key: string, job: Job, signal: AbortSignal) {
    const response = await fetch(`${base}/imports/${encodeURIComponent(job.id)}/errors/export`, {headers:{'X-Api-Key':key},signal,cache:'no-store'});
    if (!response.ok) throw await responseError(response);
    const url = URL.createObjectURL(await response.blob()); const anchor = document.createElement('a'); anchor.href=url; anchor.download=`${job.processNumber}-errors.csv`; document.body.append(anchor); anchor.click(); anchor.remove(); setTimeout(()=>URL.revokeObjectURL(url),1000);
  }
};

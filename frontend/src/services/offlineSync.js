const DB_NAME = 'eshopOfflineDB'
const DB_VERSION = 1
const PRODUCTS_STORE = 'products'
const OPERATIONS_STORE = 'productOperations'

let databasePromise

function openDatabase() {
  if (databasePromise) return databasePromise

  databasePromise = new Promise((resolve, reject) => {
    const request = indexedDB.open(DB_NAME, DB_VERSION)

    request.onupgradeneeded = () => {
      const database = request.result
      const products = database.createObjectStore(PRODUCTS_STORE, { keyPath: 'clientId' })
      products.createIndex('name', 'name', { unique: false })
      const operations = database.createObjectStore(OPERATIONS_STORE, { keyPath: 'operationId' })
      operations.createIndex('clientId', 'clientId', { unique: false })
      operations.createIndex('status', 'status', { unique: false })
    }

    request.onsuccess = () => resolve(request.result)
    request.onerror = () => reject(request.error)
  })

  return databasePromise
}

function transaction(storeNames, mode = 'readonly') {
  return openDatabase().then((database) => database.transaction(storeNames, mode))
}

export async function cacheProducts(products) {
  const cached = await readCachedProducts()
  const pending = await getPendingOperations()
  const protectedIds = new Set(pending.map((operation) => operation.clientId))
  const tx = await transaction([PRODUCTS_STORE], 'readwrite')
  const store = tx.objectStore(PRODUCTS_STORE)

  products.forEach((product) => {
    const clientId = product.clientId || product.id
    if (protectedIds.has(clientId) || cached.some((item) => item.clientId === clientId && ['pending', 'error'].includes(item.syncStatus))) return
    store.put({ ...product, clientId, syncStatus: 'synced' })
  })

  return new Promise((resolve, reject) => {
    tx.oncomplete = resolve
    tx.onerror = () => reject(tx.error)
  })
}

export async function cacheProduct(product, syncStatus = 'synced') {
  const clientId = product.clientId || product.id
  const tx = await transaction([PRODUCTS_STORE], 'readwrite')
  tx.objectStore(PRODUCTS_STORE).put({ ...product, clientId, syncStatus })
  return new Promise((resolve, reject) => {
    tx.oncomplete = resolve
    tx.onerror = () => reject(tx.error)
  })
}

export async function removeCachedProduct(clientId) {
  const tx = await transaction([PRODUCTS_STORE], 'readwrite')
  tx.objectStore(PRODUCTS_STORE).delete(clientId)
  return new Promise((resolve, reject) => {
    tx.oncomplete = resolve
    tx.onerror = () => reject(tx.error)
  })
}

export async function readCachedProducts() {
  const tx = await transaction([PRODUCTS_STORE])
  const request = tx.objectStore(PRODUCTS_STORE).getAll()
  return new Promise((resolve, reject) => {
    request.onsuccess = () => resolve(request.result)
    request.onerror = () => reject(request.error)
  })
}

async function findOperation(clientId) {
  const tx = await transaction([OPERATIONS_STORE])
  const request = tx.objectStore(OPERATIONS_STORE).index('clientId').getAll(clientId)
  return new Promise((resolve, reject) => {
    request.onsuccess = () => resolve(request.result.find((item) => item.status !== 'synced') || null)
    request.onerror = () => reject(request.error)
  })
}

export async function enqueueProductOperation({ type, clientId, currentName, product }) {
  const existing = await findOperation(clientId)
  if (type === 'DELETE' && existing?.type === 'CREATE' && existing.status !== 'synced') {
    const tx = await transaction([OPERATIONS_STORE], 'readwrite')
    tx.objectStore(OPERATIONS_STORE).delete(existing.operationId)
    await new Promise((resolve, reject) => {
      tx.oncomplete = resolve
      tx.onerror = () => reject(tx.error)
    })
    return { ...existing, type: 'DELETE', status: 'synced' }
  }
  const operation = {
    operationId: existing?.operationId || crypto.randomUUID(),
    type: existing?.type === 'CREATE' ? 'CREATE' : type,
    clientId,
    currentName: existing?.currentName || currentName || product.name,
    product,
    status: 'pending',
    attempts: existing?.attempts || 0,
    lastError: null,
    updatedAt: Date.now(),
  }
  const tx = await transaction([OPERATIONS_STORE], 'readwrite')
  tx.objectStore(OPERATIONS_STORE).put(operation)
  await new Promise((resolve, reject) => {
    tx.oncomplete = resolve
    tx.onerror = () => reject(tx.error)
  })
  if (type !== 'DELETE') await cacheProduct(product, 'pending')
  return operation
}

export async function getPendingOperations() {
  const tx = await transaction([OPERATIONS_STORE])
  const store = tx.objectStore(OPERATIONS_STORE)
  const request = store.getAll()
  return new Promise((resolve, reject) => {
    request.onsuccess = () => resolve(request.result.filter((item) => item.status === 'pending' || item.status === 'error').sort((a, b) => a.updatedAt - b.updatedAt))
    request.onerror = () => reject(request.error)
  })
}

export async function updateOperation(operation) {
  const tx = await transaction([OPERATIONS_STORE], 'readwrite')
  tx.objectStore(OPERATIONS_STORE).put(operation)
  return new Promise((resolve, reject) => {
    tx.oncomplete = resolve
    tx.onerror = () => reject(tx.error)
  })
}

export async function countPendingOperations() {
  return (await getPendingOperations()).length
}

export async function clearSyncedOperations() {
  const tx = await transaction([OPERATIONS_STORE], 'readwrite')
  const request = tx.objectStore(OPERATIONS_STORE).openCursor()
  request.onsuccess = () => {
    const cursor = request.result
    if (!cursor) return
    if (cursor.value.status === 'synced') cursor.delete()
    cursor.continue()
  }
}

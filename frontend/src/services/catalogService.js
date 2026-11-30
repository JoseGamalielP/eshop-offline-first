export const catalogApiUrl = import.meta.env.VITE_CATALOG_API_URL
import {
  cacheProduct,
  cacheProducts,
  countPendingOperations,
  enqueueProductOperation,
  getPendingOperations,
  removeCachedProduct,
  readCachedProducts,
  updateOperation,
} from './offlineSync'

function ensureCatalogApiUrl() {
  if (!catalogApiUrl) {
    throw new Error('No esta configurada la URL de Catalog.API.')
  }
}

function createCatalogUrl(path) {
  const normalizedBase = catalogApiUrl.endsWith('/') ? catalogApiUrl.slice(0, -1) : catalogApiUrl
  const normalizedPath = path.startsWith('/') ? path : `/${path}`
  const url = `${normalizedBase}${normalizedPath}`

  return catalogApiUrl.startsWith('http') ? new URL(url) : new URL(url, window.location.origin)
}

async function readJsonResponse(response) {
  const text = await response.text()

  if (!text) {
    return null
  }

  return JSON.parse(text)
}

function normalizeProductRequest(product) {
  return {
    clientId: product.clientId,
    name: product.name?.trim(),
    description: (product.description ?? product.descripcion ?? '').trim(),
    category: Array.isArray(product.category) ? product.category : [],
    imagesFiles: product.imageFiles?.trim() ?? '',
    price: Number(product.price),
  }
}

async function requestCatalog(url, options = {}, connectionMessage = 'No se pudo conectar con Catalog.API.') {
  let response

  try {
    response = await fetch(url, options)
  } catch (error) {
    if (error.name === 'AbortError') {
      throw error
    }

    throw new Error(`${connectionMessage} Verifica que ${catalogApiUrl || 'Catalog.API'} este disponible.`)
  }

  return response
}

export async function getProducts(
  {
    pageIndex = 1,
    pageSize = 10,
    name = '',
  } = {},
  signal,
) {
  ensureCatalogApiUrl()

  const url = createCatalogUrl('/products')
  url.searchParams.set('pageIndex', pageIndex)
  url.searchParams.set('pageSize', pageSize)

  if (name.trim()) {
    url.searchParams.set('name', name.trim())
  }

  try {
    const response = await requestCatalog(url, { signal }, 'No se pudo conectar con Catalog.API.')

    if (!response.ok) throw new Error(`Catalog.API respondio con el codigo ${response.status}.`)

    const data = await readJsonResponse(response)
    const serverProducts = Array.isArray(data?.data) ? data.data : []
    const cachedProducts = await readCachedProducts()
    const products = serverProducts.map((product) => {
      const clientId = product.clientId || product.id
      const localProduct = cachedProducts.find((cached) => cached.clientId === clientId || cached.id === product.id)
      const localStatus = localProduct?.syncStatus
      return {
        ...product,
        clientId,
        // syncStatus es un estado local de IndexedDB; el backend no lo guarda.
        syncStatus: localStatus === 'pending' || localStatus === 'error' ? localStatus : 'synced',
      }
    })
    await cacheProducts(products)
    return { ...data, data: products }
  } catch (error) {
    if (error.name === 'AbortError') throw error
    const cached = await readCachedProducts()
    const filtered = cached.filter((product) => !name.trim() || product.name.toLowerCase().includes(name.trim().toLowerCase()))
    const start = (pageIndex - 1) * pageSize
    return { pageIndex, pageSize, count: filtered.length, data: filtered.slice(start, start + pageSize), offline: true }
  }
}

export async function getProductById(productId, signal) {
  ensureCatalogApiUrl()

  const data = await getProducts({ pageIndex: 1, pageSize: 1000 }, signal)
  const products = Array.isArray(data?.data) ? data.data : []
  const product = products.find((item) => item.id === productId)

  if (!product) {
    throw new Error('No se encontro el producto solicitado.')
  }

  return product
}

export async function createProduct(product) {
  ensureCatalogApiUrl()

  const clientId = product.clientId || crypto.randomUUID()
  const productWithId = { ...product, clientId }

  try {
    const url = createCatalogUrl('/products')
    const response = await requestCatalog(
    url,
    {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify(normalizeProductRequest(productWithId)),
    },
    'No se pudo crear el producto.',
    )

    if (!response.ok) throw new Error(`Catalog.API respondio con el codigo ${response.status}.`)
    const result = await readJsonResponse(response)
    await cacheProduct({ ...productWithId, id: result?.id || clientId }, 'synced')
    return { ...result, clientId, offline: false }
  } catch (error) {
    await enqueueProductOperation({ type: 'CREATE', clientId, product: productWithId })
    return { clientId, offline: true, pending: true }
  }
}

export async function updateProduct(existingProduct, product) {
  ensureCatalogApiUrl()

  const clientId = existingProduct.clientId || existingProduct.id
  const productWithId = { ...product, clientId, id: existingProduct.id }

  try {
    const url = createCatalogUrl(`/products/${encodeURIComponent(existingProduct.name)}`)
    const response = await requestCatalog(
    url,
    {
      method: 'PUT',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify(normalizeProductRequest(productWithId)),
    },
    'No se pudo actualizar el producto.',
    )

    if (!response.ok) throw new Error(`Catalog.API respondio con el codigo ${response.status}.`)
    await cacheProduct(productWithId, 'synced')
    return { clientId, offline: false }
  } catch (error) {
    await enqueueProductOperation({ type: 'UPDATE', clientId, currentName: existingProduct.name, product: productWithId })
    return { clientId, offline: true, pending: true }
  }
}

export async function syncPendingProducts() {
  const operations = await getPendingOperations()
  const results = []

  for (const operation of operations) {
    try {
      const path = operation.type === 'CREATE'
        ? '/products'
        : `/products/${encodeURIComponent(operation.currentName)}`
      const method = operation.type === 'CREATE' ? 'POST' : operation.type === 'DELETE' ? 'DELETE' : 'PUT'
      const response = await requestCatalog(createCatalogUrl(path), {
        method,
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(normalizeProductRequest(operation.product)),
      })

      // Si un borrado ya no encuentra el producto, el objetivo ya está
      // cumplido; no debe quedarse reintentándose indefinidamente.
      if (!response.ok && !(operation.type === 'DELETE' && response.status === 404)) {
        throw new Error(`Catalog.API respondio con el codigo ${response.status}.`)
      }
      const result = response.status === 204 ? null : await readJsonResponse(response)
      await updateOperation({ ...operation, status: 'synced', attempts: operation.attempts + 1, lastError: null, updatedAt: Date.now() })
      if (operation.type !== 'DELETE') {
        await cacheProduct({ ...operation.product, id: result?.id || operation.product.id, clientId: operation.clientId }, 'synced')
      }
      results.push({ ...operation, status: 'synced' })
    } catch (error) {
      await updateOperation({ ...operation, status: 'error', attempts: operation.attempts + 1, lastError: error.message, updatedAt: Date.now() })
      await cacheProduct({ ...operation.product, clientId: operation.clientId }, 'error')
      results.push({ ...operation, status: 'error', lastError: error.message })
    }
  }

  return { results, pendingCount: await countPendingOperations() }
}

export { countPendingOperations }

export async function deleteProduct(product) {
  ensureCatalogApiUrl()

  try {
    const url = createCatalogUrl(`/products/${encodeURIComponent(product.name)}`)
    const response = await requestCatalog(url, { method: 'DELETE' }, 'No se pudo eliminar el producto.')
    if (!response.ok && response.status !== 404) {
      throw new Error(`No se pudo eliminar el producto. Catalog.API respondio con el codigo ${response.status}.`)
    }
    return response.status === 204 ? null : readJsonResponse(response)
  } catch (error) {
    const clientId = product.clientId || product.id
    await enqueueProductOperation({ type: 'DELETE', clientId, currentName: product.name, product: { ...product, clientId } })
    await removeCachedProduct(clientId)
    return { offline: true, pending: true }
  }
}

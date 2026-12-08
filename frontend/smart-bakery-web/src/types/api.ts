// Contratos de la API .NET (ver Docs/Api.md). Los nombres de campos
// coinciden con el JSON que serializa el backend (camelCase).

export interface UserDto {
  id: string
  username: string
  email: string
  role: string
}

export interface AuthResponse {
  accessToken: string
  expiresAt: string
  user: UserDto
}

export interface CategoryDto {
  id: string
  name: string
  description: string | null
  isActive: boolean
}

export interface ProductDto {
  id: string
  categoryId: string
  categoryName: string
  name: string
  description: string | null
  price: number
  isActive: boolean
  createdAt: string
  updatedAt: string
}

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalItems: number
  totalPages: number
}

/** Formato de error estándar del backend (ExceptionHandlingMiddleware). */
export interface ApiErrorBody {
  status: number
  message: string
  errors: Record<string, string[]>
}

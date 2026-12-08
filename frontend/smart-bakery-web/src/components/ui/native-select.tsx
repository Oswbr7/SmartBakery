import * as React from 'react'
import { ChevronDownIcon } from 'lucide-react'
import { cn } from '@/lib/utils'

/**
 * Select nativo con estilo shadcn. Se usa DENTRO de Dialogs en lugar del
 * Select de Radix: este último aplica aria-hidden al contenido del diálogo
 * mientras el trigger conserva el foco, y Chrome lo reporta como warning
 * de accesibilidad (issue conocido de Radix UI).
 */
function NativeSelect({ className, ...props }: React.ComponentProps<'select'>) {
  return (
    <div data-slot="native-select-wrapper" className="relative">
      <select
        data-slot="native-select"
        className={cn(
          'flex h-9 w-full appearance-none items-center justify-between gap-2 rounded-md border border-input bg-transparent px-3 py-2 pr-8 text-sm whitespace-nowrap shadow-xs transition-[color,box-shadow] outline-none focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50 aria-invalid:border-destructive aria-invalid:ring-destructive/20 dark:bg-input/30 dark:hover:bg-input/50',
          className,
        )}
        {...props}
      />
      <ChevronDownIcon
        aria-hidden="true"
        className="pointer-events-none absolute top-1/2 right-3 size-4 -translate-y-1/2 text-muted-foreground opacity-50 select-none"
      />
    </div>
  )
}

export { NativeSelect }

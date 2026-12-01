import { useEffect, useState } from "react";
import { FileDown, Printer } from "lucide-react";
import { Modal } from "../admin/AdminUi";
import type { OrderResponse } from "../../types/api";
import { formatCurrency, formatPeruDateTime } from "../../utils/format";

export function PreAccountTicket({ order, waiterName, printedAt, onClose }: {
  order: OrderResponse;
  waiterName: string;
  printedAt: string;
  onClose: () => void;
}) {
  const [paperWidth, setPaperWidth] = useState<58 | 80>(80);

  useEffect(() => {
    const timeout = window.setTimeout(() => window.print(), 250);
    return () => window.clearTimeout(timeout);
  }, [order.id, printedAt]);

  return <Modal title={`Precuenta · Pedido #${order.id}`} description="Documento provisional. Imprimirla no registra el pago ni cierra el pedido." onClose={onClose}>
    <div className="ticket-no-print mb-4 flex flex-wrap items-end justify-between gap-3">
      <label className="text-sm font-semibold text-slate-700">Ancho del papel<select className="field-input mt-1 block py-2" onChange={(event) => setPaperWidth(Number(event.target.value) as 58 | 80)} value={paperWidth}><option value={58}>58 mm</option><option value={80}>80 mm</option></select></label>
      <div className="flex gap-2"><button className="button-secondary" onClick={onClose} type="button">Cerrar</button><button className="button-secondary" onClick={() => window.print()} type="button"><FileDown size={16} />Guardar PDF</button><button className="button-primary" onClick={() => window.print()} type="button"><Printer size={16} />Imprimir cuenta</button></div>
    </div>
    <style>{`@media print { @page { size: ${paperWidth}mm auto; margin: 2mm; } }`}</style>
    <article className="pre-account-print mx-auto w-full max-w-[74mm] border border-dashed border-slate-300 bg-white p-4 font-mono text-xs leading-relaxed text-black" data-paper={paperWidth}>
      <header className="border-b border-dashed border-black pb-2 text-center">
        <img alt="Cevichería Periquito" className="mx-auto size-20 object-contain" src="/logo-periquito.png" />
        <p className="mt-1 text-lg font-black tracking-wide">CEVICHERÍA PERIQUITO</p>
        <p className="mt-1 text-xl font-black">PRECUENTA</p>
        <p className="font-bold">PENDIENTE DE PAGO</p>
      </header>
      <section className="space-y-0.5 border-b border-dashed border-black py-2">
        <p><strong>PEDIDO:</strong> #{order.id}</p><p><strong>MESA:</strong> {order.tableNumber == null ? "Para llevar" : `Mesa ${order.tableNumber}`}</p>
        <p><strong>MESERO:</strong> {waiterName || order.waiterUsername}</p><p><strong>FECHA:</strong> {formatPeruDateTime(printedAt)}</p>
      </section>
      <ol className="space-y-2 border-b border-dashed border-black py-3">
        {order.details.map((item) => <li className="break-inside-avoid" key={item.id}>
          <div className="flex justify-between gap-2 font-bold"><span>{item.quantity} × {item.dishName}{item.isCustom && " · Misceláneo"}</span><span>{formatCurrency(item.subtotal)}</span></div>
          <p>{formatCurrency(item.unitPrice)} por unidad</p>
          {item.observations && <p>Observaciones: {item.observations}</p>}
        </li>)}
      </ol>
      <div className="flex justify-between py-3 text-base font-black"><span>TOTAL A PAGAR</span><span>{formatCurrency(order.total)}</span></div>
      <section className="border-t border-dashed border-black py-2"><p><strong>Medios de pago:</strong> Efectivo y Yape</p><p className="mt-2 text-center">¡Gracias por tu visita!</p></section>
      <footer className="border-t border-dashed border-black pt-2 text-center text-[10px] font-bold uppercase">Documento interno sin validez tributaria</footer>
    </article>
  </Modal>;
}

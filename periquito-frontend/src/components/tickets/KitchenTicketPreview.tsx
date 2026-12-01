import { useEffect, useState } from "react";
import { Printer, X } from "lucide-react";
import { Modal } from "../admin/AdminUi";
import type { KitchenTicketResponse } from "../../types/api";
import { formatPeruDateTime } from "../../utils/format";

interface Props {
  ticket: KitchenTicketResponse;
  isReprint: boolean;
  onClose: () => void;
}

export function KitchenTicketPreview({ ticket, isReprint, onClose }: Props) {
  const [paperWidth, setPaperWidth] = useState<58 | 80>(80);
  const [printing, setPrinting] = useState(false);

  useEffect(() => {
    if (!printing) return;
    const timeout = window.setTimeout(() => {
      window.print();
      setPrinting(false);
    }, 100);
    return () => window.clearTimeout(timeout);
  }, [printing]);

  return <Modal size="md" title={isReprint ? `Reimpresión · Comanda #${ticket.number}` : `Comanda #${ticket.number} lista`} description={`Pedido #${ticket.orderId} · Mesa ${ticket.tableNumber ?? "Para llevar"}`} onClose={onClose}>
    <div className="ticket-no-print mb-4 flex flex-wrap items-center justify-between gap-3">
      <label className="text-sm font-semibold text-slate-700">Ancho del papel
        <select className="field-input mt-1 block py-2" onChange={(event) => setPaperWidth(Number(event.target.value) as 58 | 80)} value={paperWidth}>
          <option value={80}>80 mm</option><option value={58}>58 mm</option>
        </select>
      </label>
      <div className="flex gap-2"><button className="button-secondary" onClick={onClose} type="button"><X size={16} />Cerrar</button><button className="button-primary" onClick={() => setPrinting(true)} type="button"><Printer size={16} />Imprimir</button></div>
    </div>
    <style>{`@media print { @page { size: ${paperWidth}mm auto; margin: 2mm; } }`}</style>
    <article className="kitchen-ticket-print mx-auto w-full max-w-[74mm] border border-dashed border-slate-300 bg-white p-4 font-mono text-xs leading-relaxed text-black" data-paper={paperWidth}>
      {isReprint && <p className="mb-2 text-center text-sm font-black">REIMPRESIÓN</p>}
      <header className="border-b border-black pb-2 text-center">
        <p className="text-lg font-black tracking-wide">CEVICHERÍA PERIQUITO</p>
        <p className="mt-1 text-base font-bold">{ticket.type.toLocaleUpperCase("es")}</p>
        <p className="mt-1 text-xl font-black">COMANDA #{ticket.number}</p>
      </header>
      <section className="space-y-0.5 border-b border-black py-2">
        <p><strong>PEDIDO:</strong> #{ticket.orderId}</p>
        <p><strong>MESA:</strong> {ticket.tableNumber ?? "Para llevar"}</p>
        <p><strong>MESERO:</strong> {ticket.waiterName}</p>
        <p><strong>FECHA:</strong> {formatPeruDateTime(ticket.createdAt)}</p>
        <p><strong>RESPONSABLE:</strong> {ticket.createdBy}</p>
      </section>
      <ol className="space-y-3 py-3">
        {ticket.lines.map((line) => <li className="break-inside-avoid border-b border-dotted border-black pb-2" key={`${line.sourceOrderDetailId}-${line.action}`}>
          {line.action === "Correccion" && <p className="font-black">CORRECCIÓN · COMANDA #{line.referenceTicketNumber ?? "—"}</p>}
          {line.action === "Anulacion" && <p className="font-black">ANULACIÓN · COMANDA #{line.referenceTicketNumber ?? "—"}</p>}
          <p className="text-sm font-black">{line.action === "Anulacion" ? line.previousQuantity ?? 0 : line.quantity} × {line.itemName}</p>
          {line.action === "Correccion" && line.previousQuantity !== null && <p>Antes: {line.previousQuantity} · Ahora: {line.quantity}</p>}
          {line.previousObservations && line.previousObservations !== line.observations && <p>Observación anterior: <strong>{line.previousObservations}</strong></p>}
          {line.observations && <p className="font-black">OBSERVACIÓN: {line.observations}</p>}
          {line.action === "Correccion" && line.previousObservations && !line.observations && <p className="font-black">OBSERVACIÓN: Ninguna</p>}
          {ticket.reason && <p className="font-black">MOTIVO: {ticket.reason}</p>}
        </li>)}
      </ol>
      <footer className="border-t border-black pt-2 text-center text-[10px]">Copia para cocina · Sin información de venta</footer>
    </article>
  </Modal>;
}

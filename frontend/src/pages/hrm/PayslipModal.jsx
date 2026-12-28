import { Modal } from '../../components/ui';

export function inr(val) {
  return `₹${Number(val || 0).toLocaleString('en-IN')}`;
}

export default function PayslipModal({ slip, onClose }) {
  if (!slip) return null;
  return (
    <Modal
      title={`Payslip · ${slip.month}`}
      large
      onClose={onClose}
      footer={
        <>
          <button className="btn btn-secondary" onClick={onClose}>Close</button>
          <button className="btn btn-primary" onClick={() => window.print()}>Print Payslip</button>
        </>
      }
    >
      <div className="spread" style={{ marginBottom: 14, paddingBottom: 12, borderBottom: '1px solid var(--border)' }}>
        <div>
          <div style={{ fontSize: 17, fontWeight: 700 }}>{slip.employeeName}</div>
          <div className="muted">{slip.employeeCode} · {slip.designation} · {slip.departmentName}</div>
        </div>
        <div style={{ textAlign: 'right' }}>
          <div style={{ fontSize: 12, color: 'var(--text-3)' }}>Net Payable</div>
          <div style={{ fontSize: 20, fontWeight: 800, color: 'var(--teal-700)' }}>{inr(slip.netPay)}</div>
        </div>
      </div>

      <div className="detail-rows" style={{ marginBottom: 16 }}>
        <div className="detail-row"><span className="k">Paid Days / Working Days</span><span className="v">{slip.paidDays} / {slip.workingDays}</span></div>
        <div className="detail-row"><span className="k">LOP Days</span><span className="v">{slip.lopDays}</span></div>
        <div className="detail-row"><span className="k">Overtime Hours</span><span className="v">{slip.overtimeHours} hrs</span></div>
      </div>

      <div className="grid-2">
        <div className="card card-pad" style={{ boxShadow: 'none', background: 'var(--bg)' }}>
          <div style={{ fontWeight: 700, marginBottom: 10 }}>Earnings</div>
          <div className="detail-rows">
            <div className="detail-row"><span className="k">Basic</span><span className="v">{inr(slip.basicAmount)}</span></div>
            <div className="detail-row"><span className="k">HRA</span><span className="v">{inr(slip.hraAmount)}</span></div>
            <div className="detail-row"><span className="k">Special Allowance</span><span className="v">{inr(slip.specialAmount)}</span></div>
            <div className="detail-row"><span className="k">Overtime</span><span className="v">{inr(slip.otAmount)}</span></div>
            <div className="detail-row"><span className="k">Night Shift Allowance</span><span className="v">{inr(slip.nightAmount)}</span></div>
            <div className="detail-row" style={{ fontWeight: 700 }}><span className="k">Gross Earnings</span><span className="v">{inr(slip.grossEarnings)}</span></div>
          </div>
        </div>

        <div className="card card-pad" style={{ boxShadow: 'none', background: 'var(--bg)' }}>
          <div style={{ fontWeight: 700, marginBottom: 10 }}>Deductions</div>
          <div className="detail-rows">
            <div className="detail-row"><span className="k">Provident Fund (PF)</span><span className="v">{inr(slip.pfAmount)}</span></div>
            <div className="detail-row"><span className="k">ESI</span><span className="v">{inr(slip.esiAmount)}</span></div>
            <div className="detail-row"><span className="k">Professional Tax (PT)</span><span className="v">{inr(slip.ptAmount)}</span></div>
            <div className="detail-row"><span className="k">Income Tax (TDS)</span><span className="v">{inr(slip.tdsAmount)}</span></div>
            <div className="detail-row"><span className="k">LOP Deduction</span><span className="v">{inr(slip.lopDeduction)}</span></div>
            <div className="detail-row" style={{ fontWeight: 700 }}><span className="k">Total Statutory</span><span className="v">{inr(slip.totalDeductions)}</span></div>
          </div>
        </div>
      </div>
    </Modal>
  );
}

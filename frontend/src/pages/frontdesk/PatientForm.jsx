export const emptyPatient = () => ({
  firstName: '', lastName: '', dateOfBirth: '', gender: '', bloodGroup: '',
  phone: '', email: '',
  addressLine1: '', city: '', state: '', postalCode: '', country: 'India',
  emergencyContactName: '', emergencyContactRelationship: '', emergencyContactPhone: '',
  insuranceProvider: '', insurancePolicyNumber: '', insuranceValidTill: '',
  notes: '',
});

export function validatePatient(p) {
  const e = {};
  if (!p.firstName?.trim()) e.firstName = 'First name is required';
  if (!p.lastName?.trim()) e.lastName = 'Last name is required';
  if (!p.dateOfBirth) e.dateOfBirth = 'Date of birth is required';
  else if (new Date(p.dateOfBirth) > new Date()) e.dateOfBirth = 'Date of birth cannot be in the future';
  if (!p.gender) e.gender = 'Select a gender';
  if (!p.phone?.trim()) e.phone = 'Phone number is required';
  else if (!/^[+\d][\d\s-]{6,16}$/.test(p.phone.trim())) e.phone = 'Enter a valid phone number';
  if (p.email && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(p.email)) e.email = 'Enter a valid email';
  if (!p.addressLine1?.trim()) e.addressLine1 = 'Address is required';
  if (!p.city?.trim()) e.city = 'City is required';
  if (!p.state?.trim()) e.state = 'State is required';
  if (!p.postalCode?.trim()) e.postalCode = 'Postal code is required';
  else if (!/^[\dA-Za-z -]{4,10}$/.test(p.postalCode.trim())) e.postalCode = 'Enter a valid postal code';
  if (!p.emergencyContactName?.trim()) e.emergencyContactName = 'Emergency contact name is required';
  if (!p.emergencyContactPhone?.trim()) e.emergencyContactPhone = 'Emergency contact phone is required';
  else if (!/^[+\d][\d\s-]{6,16}$/.test(p.emergencyContactPhone.trim())) e.emergencyContactPhone = 'Enter a valid phone number';
  return e;
}

export function payloadFor(p) {
  return {
    firstName: p.firstName, lastName: p.lastName, dateOfBirth: p.dateOfBirth,
    gender: p.gender, bloodGroup: p.bloodGroup || undefined,
    phone: p.phone, email: p.email || undefined,
    address: {
      line1: p.addressLine1, city: p.city, state: p.state,
      postalCode: p.postalCode, country: p.country || undefined,
    },
    emergencyContact: {
      name: p.emergencyContactName,
      relationship: p.emergencyContactRelationship || undefined,
      phone: p.emergencyContactPhone,
    },
    insurance: (p.insuranceProvider || p.insurancePolicyNumber) ? {
      provider: p.insuranceProvider || undefined,
      policyNumber: p.insurancePolicyNumber || undefined,
      validTill: p.insuranceValidTill || undefined,
    } : undefined,
    notes: p.notes || undefined,
  };
}

export function applyExtracted(p, ex) {
  // Map an AI extraction response onto form state, keeping blanks when fields are missing.
  const g = (k) => (ex && (ex[k] ?? ex.patient?.[k])) ?? '';
  const a = ex?.address || ex.patient?.address || {};
  const ins = ex?.insurance || ex.patient?.insurance || {};
  const next = {
    ...p,
    firstName: g('firstName') || p.firstName,
    lastName: g('lastName') || p.lastName,
    dateOfBirth: g('dateOfBirth') || g('dob') || p.dateOfBirth,
    gender: g('gender') || p.gender,
    bloodGroup: g('bloodGroup') || p.bloodGroup,
    phone: g('phone') || g('phoneNumber') || p.phone,
    email: g('email') || p.email,
    addressLine1: a.line1 || a.addressLine1 || a.street || p.addressLine1,
    city: a.city || p.city,
    state: a.state || a.region || p.state,
    postalCode: a.postalCode || a.zip || a.zipCode || p.postalCode,
    country: a.country || p.country,
    emergencyContactName: g('emergencyContactName') || (ex?.emergencyContact?.name) || p.emergencyContactName,
    emergencyContactPhone: g('emergencyContactPhone') || (ex?.emergencyContact?.phone) || p.emergencyContactPhone,
    emergencyContactRelationship: g('emergencyContactRelationship') || (ex?.emergencyContact?.relationship) || p.emergencyContactRelationship,
    insuranceProvider: ins.provider || ins.company || ins.insuranceProvider || p.insuranceProvider,
    insurancePolicyNumber: ins.policyNumber || ins.memberId || p.insurancePolicyNumber,
    insuranceValidTill: ins.validTill || ins.expiry || p.insuranceValidTill,
  };
  if (next.dateOfBirth) {
    const d = new Date(next.dateOfBirth);
    if (!isNaN(d)) next.dateOfBirth = d.toISOString().slice(0, 10);
  }
  return next;
}

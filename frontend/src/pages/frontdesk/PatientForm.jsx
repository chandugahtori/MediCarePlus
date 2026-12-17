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
    firstName: p.firstName.trim(),
    lastName: p.lastName.trim(),
    dob: p.dateOfBirth,
    gender: p.gender,
    bloodGroup: p.bloodGroup || undefined,
    phone: p.phone.trim(),
    email: p.email?.trim() || undefined,
    address: p.addressLine1?.trim() || undefined,
    city: p.city.trim(),
    state: p.state?.trim() || undefined,
    zip: p.postalCode?.trim() || undefined,
    emergencyContactName: p.emergencyContactName?.trim() || undefined,
    emergencyContactPhone: p.emergencyContactPhone?.trim() || undefined,
    insuranceProvider: p.insuranceProvider?.trim() || undefined,
    insuranceNumber: p.insurancePolicyNumber?.trim() || undefined,
    status: 'Active',
  };
}

function normalizeGender(val) {
  if (val === 1 || val === 'Male') return 'Male';
  if (val === 2 || val === 'Female') return 'Female';
  if (val === 3 || val === 'Other') return 'Other';
  return '';
}

export function applyExtracted(p, ex) {
  // Map an AI extraction response (flat PatientPrefillDto or nested shape) onto form state.
  const g = (k) => (ex && (ex[k] ?? ex.patient?.[k])) ?? '';
  const a = (ex?.address && typeof ex.address === 'object')
    ? ex.address
    : (ex?.patient?.address && typeof ex.patient.address === 'object' ? ex.patient.address : {});
  const ins = (ex?.insurance && typeof ex.insurance === 'object')
    ? ex.insurance
    : (ex?.patient?.insurance && typeof ex.patient.insurance === 'object' ? ex.patient.insurance : {});
  const flatAddress = typeof ex?.address === 'string' ? ex.address : '';
  const extractedGender = normalizeGender(g('gender'));

  const next = {
    ...p,
    firstName: g('firstName') || p.firstName,
    lastName: g('lastName') || p.lastName,
    dateOfBirth: g('dateOfBirth') || g('dob') || p.dateOfBirth,
    gender: extractedGender || p.gender,
    bloodGroup: g('bloodGroup') || p.bloodGroup,
    phone: g('phone') || g('phoneNumber') || p.phone,
    email: g('email') || p.email,
    addressLine1: flatAddress || a.line1 || a.addressLine1 || a.street || p.addressLine1,
    city: g('city') || a.city || p.city,
    state: g('state') || a.state || a.region || p.state,
    postalCode: g('zip') || g('postalCode') || a.postalCode || a.zip || a.zipCode || p.postalCode,
    country: g('country') || a.country || p.country,
    emergencyContactName: g('emergencyContactName') || (ex?.emergencyContact?.name) || p.emergencyContactName,
    emergencyContactPhone: g('emergencyContactPhone') || (ex?.emergencyContact?.phone) || p.emergencyContactPhone,
    emergencyContactRelationship: g('emergencyContactRelationship') || (ex?.emergencyContact?.relationship) || p.emergencyContactRelationship,
    insuranceProvider: g('insuranceProvider') || ins.provider || ins.company || ins.insuranceProvider || p.insuranceProvider,
    insurancePolicyNumber: g('insuranceNumber') || g('insurancePolicyNumber') || ins.policyNumber || ins.memberId || p.insurancePolicyNumber,
    insuranceValidTill: g('insuranceValidTill') || ins.validTill || ins.expiry || p.insuranceValidTill,
  };
  if (next.dateOfBirth) {
    const isoMatch = String(next.dateOfBirth).match(/^(\d{4}-\d{2}-\d{2})/);
    if (isoMatch) {
      next.dateOfBirth = isoMatch[1];
    } else {
      const d = new Date(next.dateOfBirth);
      if (!isNaN(d)) next.dateOfBirth = d.toISOString().slice(0, 10);
    }
  }
  return next;
}

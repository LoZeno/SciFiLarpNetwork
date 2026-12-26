import { medicalChemistryLabRelation } from '../api/siren';
import { WorkbenchPage, type WorkbenchKind } from './WorkbenchPage';

const medicalChemistryLab: WorkbenchKind = {
  relation: medicalChemistryLabRelation,
  title: 'workbenches.medicalChemistryLab',
};

/** Makes medicines from ingredient cards (WEBFORM-24). */
export function MedicalChemistryLabPage() {
  return <WorkbenchPage kind={medicalChemistryLab} />;
}

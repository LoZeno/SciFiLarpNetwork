import { biochemistryLabRelation } from '../api/siren';
import { WorkbenchPage, type WorkbenchKind } from './WorkbenchPage';

const biochemistryLab: WorkbenchKind = {
  relation: biochemistryLabRelation,
  title: 'workbenches.biochemistryLab',
};

/** Makes toxins and drugs from ingredient cards (WEBFORM-23). */
export function BiochemistryLabPage() {
  return <WorkbenchPage kind={biochemistryLab} />;
}

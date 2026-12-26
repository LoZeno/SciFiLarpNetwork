import { technicalWorkbenchRelation } from '../api/siren';
import { WorkbenchPage, type WorkbenchKind } from './WorkbenchPage';

const technicalWorkbench: WorkbenchKind = {
  relation: technicalWorkbenchRelation,
  title: 'workbenches.technicalWorkbench',
};

/** Makes items from item cards (WEBFORM-25). */
export function TechnicalWorkbenchPage() {
  return <WorkbenchPage kind={technicalWorkbench} />;
}

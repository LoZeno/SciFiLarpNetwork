import { useNavigate } from 'react-router-dom';
import { deviceNotRegisteredCode, deviceRegistrationPath } from '../device/deviceApi';
import { characterSessionEndedCode, type SignInLocationState } from '../networks/characterSession';
import { networkSignInPath } from '../networks/deviceNetworks';
import { withoutAsking } from './unsavedText';

/** Sends the player on when a request says that the session or the device is no longer known. */
export function useLostAccess(networkCode: string): (code: string) => boolean {
  const navigate = useNavigate();
  return (code) => {
    if (code === characterSessionEndedCode) {
      const state: SignInLocationState = { arrival: 'sessionEnded' };
      navigate(networkSignInPath(networkCode), { replace: true, state: withoutAsking(state) });
      return true;
    }
    if (code === deviceNotRegisteredCode) {
      navigate(deviceRegistrationPath, { replace: true, state: withoutAsking() });
      return true;
    }
    return false;
  };
}

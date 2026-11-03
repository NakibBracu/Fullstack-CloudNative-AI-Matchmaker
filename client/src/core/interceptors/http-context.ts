import { HttpContextToken } from '@angular/common/http';

// This token defaults to false. 
// If true, the global interceptor will ignore 401 errors.
export const SKIP_GLOBAL_401 = new HttpContextToken<boolean>(() => false);
// Slide 13: Production points at the production API. Never type this URL into a service: the services read it from here.
// The API must list the origin that serves THIS Angular app in Cors__AllowedOrigins__0, or the browser blocks every call.
export const environment = {
  apiUrl: 'https://REPLACE-WITH-THE-PRODUCTION-API'
};

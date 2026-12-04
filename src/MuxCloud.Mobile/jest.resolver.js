// Jest resolver: mirrors metro.config.js. Bare imports made from shared dashboard modules and from the vendored
// @mux/sdk resolve as if they were made from this project, so tests never depend on the dashboard's node_modules and
// never load a second copy.
const path = require('path');
const { sharedRoots } = require('./sharing.config');

const projectRoot = __dirname;
const sharedPrefixes = [sharedRoots.dashboardSrc + path.sep, sharedRoots.muxSdkRoot + path.sep];

function isBare(request) {
  return !request.startsWith('.') && !path.isAbsolute(request);
}

module.exports = function resolveRequest(request, options) {
  const fromShared = typeof options.basedir === 'string' && sharedPrefixes.some((prefix) => (options.basedir + path.sep).startsWith(prefix));
  if (fromShared && isBare(request)) {
    return options.defaultResolver(request, { ...options, basedir: projectRoot });
  }
  return options.defaultResolver(request, options);
};

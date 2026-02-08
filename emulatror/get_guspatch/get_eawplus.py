#! /usr/bin/python3

# get_eawplus.py - Download/extract "Eawplus" GUS patch set
#                  (Eawpatches + Izumo [required + optional] + Eawplus)
# (C) 2017 kakurasan
# Licensed under MIT

from urllib.request import urlopen
import optparse
import tempfile
import tarfile
import locale
import shutil
import errno
import sys
import os

# Changelog
# 2025/12/27
# Fixed to work with Python 3.13. (Ru^3)
# Changed missing download URL. (Ru^3)
version = '20251227'

# Backup archive.org URL in case the file link is lost
# https://web.archive.org/web/20140628134220/http://gentoo.gg3.net/distfiles/eawpats12_full.tar.gz
# https://web.archive.org/web/20060513095333/http://www.linet.gr.jp/%7Etamuki/timidity/eawplus/guspat-20000706-required.tar.gz
# https://web.archive.org/web/20060513095333/http://www.linet.gr.jp/%7Etamuki/timidity/eawplus/guspat-20000706-optional.tar.gz
# https://web.archive.org/web/20060513095333/http://www.linet.gr.jp/%7Etamuki/timidity/eawplus/eawplus-12.1.tar.gz
g_src = ('https://ftp.iij.ad.jp/pub/linux/gentoo/distfiles/85/eawpats12_full.tar.gz',
         'http://distcache.freebsd.org/local-distfiles/nork/guspat-20000706-required.tar.gz',
         'http://distcache.freebsd.org/local-distfiles/nork/guspat-20000706-optional.tar.gz',
         'http://distcache.freebsd.org/local-distfiles/nork/eawplus-12.1.tar.gz')


class OptParser (optparse.OptionParser):
  _opts = \
  (
    optparse.make_option ('-u', '--update-cfg', dest = 'update_cfg', action = 'store_true', help = 'update .cfg files for TiMidity++', default = False),
  )
  _config = \
  {
    'usage'       : '%prog (-u/--update-cfg) (DIRECTORY)',
    'version'     : '%prog ' + version,
    'option_list' : _opts
  }
  def __init__ (self):
    optparse.OptionParser.__init__ (self, **self._config)

class Unsuccessful (Exception):
  def __init__ (self, message):
    self._message = message
  def __str__ (self):
    return self._message


def download_file (url, filename, fallback = False):
  print ('Downloading {0}{1} ...'.format (url, ' (fallback)' if fallback else ''))
  try:
    f_url = urlopen (url)
    try:
      with open (filename, 'wb') as f_out:
        while True:
          buf = f_url.read (8192)
          if not buf:
            break
          f_out.write (buf)
    finally:
      f_url.close ()
  except IOError as e:
    if not fallback:
      return download_file ('http://web.archive.org/web/' + url, filename, fallback = True)
    else:
      return 'Could not download "{0}": {1}'.format (url, e)

def main ():
  locale.setlocale (locale.LC_ALL, '')

  opt_parser = OptParser ()
  options, args = opt_parser.parse_args ()

  if len (args) > 0:
    outdir = args[0]
    try:
      os.makedirs (outdir)
    except OSError as e:
      if e.errno != errno.EEXIST:
        return 'Could not create directory "{0}": {1}'.format (outdir, e)
    try:
      os.chdir (outdir)
    except OSError as e:
      return 'Could not move to directory "{0}": {1}'.format (outdir, e)

  tempdir = tempfile.mkdtemp ()
  try:
    for url in g_src:
      filename = os.path.basename (url)
      filepath = os.path.join (tempdir, filename)

      # Download
      error = download_file (url, filepath)
      if error:
        print ('Download failed.')
        raise Unsuccessful (error)

      # Extract
      print ('Extracting {0} ...'.format (filename))
      try:
        with tarfile.open (os.path.join (tempdir, filename), 'r|gz') as f_tar:
          f_tar.extractall(filter='data')
      except Exception as e:
        raise Unsuccessful ('Could not extract file "{0}": {1}'.format (url, e))
      print ('Deleting {0} ...'.format (filename))
      os.unlink (filepath)

    # Update .cfg files if the option '-u' ('--update-cfg') is specified
    if options.update_cfg:
      # Write timidity.cfg for Eawpatches
      cwd = os.getcwd ()
      cfg_path = os.path.join ('eawpats', 'timidity.cfg')
      print ('Writing {0} ...'.format (cfg_path))
      try:
        with open (cfg_path, 'w', encoding = 'ascii') as f_out_cfg:
          f_out_cfg.write ('dir {0}\n'.format (os.path.join (cwd, 'eawpats')))
          for name in ('gravis', 'gsdrums', 'gssfx', 'xgmap2'):
            f_out_cfg.write ('source {0}.cfg\n'.format (name))
      except IOError as e:
        raise Unsuccessful ('Could not write to file "{0}": {1}'.format (cfg_path, e))

      # Update timidity.cfg for Eawplus
      cfg_temp_path = os.path.join (tempdir, 'timidity.cfg')
      cfg_path = os.path.join ('timidity', 'timidity.cfg')
      print ('Updating {0} ...'.format (cfg_path))
      try:
        with open (cfg_path, 'r', encoding = 'ascii') as f_in_cfg:
          with open (cfg_temp_path, 'w', encoding = 'ascii') as f_out_cfg:
            for l in f_in_cfg:
              if l.startswith ('dir '):
                l = l.replace ('/usr/share/timidity/eawpats', os.path.join (cwd, 'eawpats'))
                l = l.replace ('/usr/share/timidity', cwd)
              f_out_cfg.write (l)
        os.unlink (cfg_path)
        shutil.move (cfg_temp_path, 'timidity')
      except IOError as e:
        raise Unsuccessful ('Could not update file "{0}": {1}'.format (cfg_path, e))
  except Unsuccessful as e:
    return e
  finally:
    print ('Deleting temporary directory ...')
    shutil.rmtree (tempdir)
  print ('Done.')


if __name__ == '__main__':
  sys.exit (main ())
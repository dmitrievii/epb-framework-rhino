import unittest
from campaign_control import AttemptRunner

class CampaignControlTests(unittest.TestCase):
    def test_independent_probes_continue_and_dependencies_block(self):
        summary = {}; saves = []; visited = []
        runner = AttemptRunner(summary, lambda:saves.append(True))
        def fail():
            raise ValueError('primary discrepancy')
        self.assertFalse(runner.execute('primary',fail))
        self.assertFalse(runner.execute('dependent',lambda:visited.append('bad'),('primary',)))
        self.assertTrue(runner.execute('independent',lambda:visited.append('good')))
        self.assertEqual(visited,['good'])
        self.assertEqual(summary['attempts']['primary']['error'],'primary discrepancy')
        self.assertEqual(summary['attempts']['dependent']['dependencies'],['primary'])
        self.assertEqual(len(saves),3)
        with self.assertRaises(RuntimeError): runner.require_success()

    def test_success_and_duplicate_guard(self):
        runner = AttemptRunner({},lambda:None)
        self.assertTrue(runner.execute('build',lambda:None))
        self.assertTrue(runner.execute('test',lambda:None,('build',)))
        runner.require_success()
        with self.assertRaises(RuntimeError): runner.execute('test',lambda:None)

if __name__ == '__main__':
    unittest.main()

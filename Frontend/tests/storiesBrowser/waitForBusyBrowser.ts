import { configure } from 'storybook/test';

/** The default wait of one second is too short when every processor is busy with the other stories. */
configure({ asyncUtilTimeout: 5000 });
